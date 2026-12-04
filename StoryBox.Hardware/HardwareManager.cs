using System.Device.Gpio;
using System.Reflection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using StoryBox.Core;
using StoryBox.Core.Hardware;
using StoryBox.Hardware.Gpio;
using StoryBox.Hardware.Rfid;

namespace StoryBox.Hardware;

/// <summary>
/// Creates the real GPIO/SPI devices from the configuration and rebuilds them when it changes.
/// A failing component is reported in the status but does not affect the others.
/// </summary>
internal sealed class HardwareManager(
    IHardwareConfigurationService configurationService,
    SwitchableRfidReader rfidReader,
    StartupGate startupGate,
    ILogger<HardwareManager> logger) : IHostedService, IInputSource, IHardwareStatusProvider, IDisposable
{
    private readonly SemaphoreSlim _applyLock = new(1, 1);
    private readonly List<IDisposable> _devices = [];
    private GpioController? _controller;
    private volatile IReadOnlyList<HardwareComponentStatus> _status = [];

    public event EventHandler<InputEvent>? InputReceived;

    public event EventHandler? Changed;

    public IReadOnlyList<HardwareComponentStatus> Current => _status;

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        configurationService.Changed += OnConfigurationChanged;
        await ApplyAsync(cancellationToken);
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        configurationService.Changed -= OnConfigurationChanged;

        // Must never throw: an exception here aborts the process during shutdown. Therefore the (possibly already
        // cancelled) shutdown token is not used; the hardware is released even if the lock was not acquired.
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        var locked = await _applyLock.WaitAsync(TimeSpan.FromSeconds(5), CancellationToken.None);
        try
        {
            TearDown();
            logger.LogInformation("Hardware released after {Elapsed} ms", stopwatch.ElapsedMilliseconds);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Error while releasing the hardware");
        }
        finally
        {
            if (locked)
            {
                _applyLock.Release();
            }
        }
    }

    public void Dispose()
    {
        TearDown();
        _applyLock.Dispose();
    }

    private async void OnConfigurationChanged(object? sender, EventArgs e)
    {
        try
        {
            await ApplyAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Applying the hardware configuration failed");
        }
    }

    private async Task ApplyAsync(CancellationToken cancellationToken)
    {
        await _applyLock.WaitAsync(cancellationToken);
        try
        {
            TearDown();

            var configuration = await configurationService.GetAsync(cancellationToken);
            var validation = HardwareConfigurationValidator.Validate(configuration);
            foreach (var warning in validation.Warnings)
            {
                logger.LogWarning("Hardware configuration: {Warning}", warning);
            }

            if (!validation.IsValid)
            {
                foreach (var error in validation.Errors)
                {
                    logger.LogError("Hardware configuration: {Error}", error);
                }

                Publish([new HardwareComponentStatus(CoreText.Get("Hw.Component.Configuration"), false, string.Join(" ", validation.Errors))]);
                return;
            }

            Publish(Build(configuration));
        }
        finally
        {
            _applyLock.Release();
        }
    }

    private List<HardwareComponentStatus> Build(HardwareConfiguration configuration)
    {
        var status = new List<HardwareComponentStatus>();

        status.Add(TryCreate(CoreText.Get("Hw.Component.Rfid"), () =>
        {
            var reader = new Mfrc522RfidReader(configuration.RfidChipSelect, configuration.RfidResetPin);
            rfidReader.Replace(reader);
            _devices.Add(reader);
            return $"MFRC522 {reader.Version}";
        }));

        try
        {
            _controller = new GpioController();
            logger.LogInformation(
                "GPIO libraries: System.Device.Gpio {GpioVersion}, Iot.Device.Bindings {BindingsVersion}",
                VersionOf(typeof(GpioController)),
                VersionOf(typeof(Iot.Device.Button.GpioButton)));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "GPIO controller could not be opened");
            status.Add(new HardwareComponentStatus(CoreText.Get("Hw.Component.Gpio"), false, ex.Message));
            return status;
        }

        status.Add(TryCreate(CoreText.Get("Hw.Component.Encoder"), () =>
        {
            _devices.Add(new GpioEncoderInput(configuration.EncoderPinA, configuration.EncoderPinB, _controller, Raise, logger));
            return null;
        }));

        foreach (var button in configuration.Buttons.Where(b => b.Enabled))
        {
            status.Add(TryCreate(button.Name, () =>
            {
                _devices.Add(new GpioButtonInput(button, _controller, Raise, logger));
                return null;
            }));
        }

        if (configuration.StatusLedPin is { } ledPin)
        {
            status.Add(TryCreate(CoreText.Get("Hw.Component.StatusLed"), () =>
            {
                var led = new GpioStatusLed(ledPin, _controller);
                _devices.Add(led);

                // On as soon as the startup jingle plays (immediately after a reconfiguration).
                _ = startupGate.Started.ContinueWith(
                    _ => TurnOn(led), CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);
                return null;
            }));
        }

        return status;
    }

    private void TurnOn(GpioStatusLed led)
    {
        try
        {
            led.TurnOn();
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Status LED could not be switched on");
        }
    }

    private static string VersionOf(Type type) =>
        type.Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
        ?? type.Assembly.GetName().Version?.ToString()
        ?? "unknown";

    private HardwareComponentStatus TryCreate(string component, Func<string?> create)
    {
        try
        {
            var info = create();
            logger.LogInformation("Hardware {Component} initialized {Info}", component, info);
            return new HardwareComponentStatus(component, true, info);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Hardware {Component} could not be initialized", component);
            return new HardwareComponentStatus(component, false, ex.Message);
        }
    }

    private void TearDown()
    {
        rfidReader.Replace(null);

        // Devices before the shared controller.
        foreach (var device in Enumerable.Reverse(_devices))
        {
            try
            {
                device.Dispose();
            }
            catch (Exception ex)
            {
                // Expected on the Raspberry Pi: unregistering the pin callback makes the libgpiod driver re-open
                // the still requested line ("Device or resource busy"). The line is released together with the
                // controller below, so this is harmless.
                logger.LogDebug(ex, "Error while releasing {Device}", device.GetType().Name);
            }
        }

        _devices.Clear();
        try
        {
            _controller?.Dispose();
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Error while releasing the GPIO controller");
        }

        _controller = null;
    }

    private void Raise(InputEvent inputEvent) => InputReceived?.Invoke(this, inputEvent);

    private void Publish(IReadOnlyList<HardwareComponentStatus> status)
    {
        _status = status;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
