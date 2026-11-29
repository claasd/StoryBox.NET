using System.Device.Spi;
using Iot.Device.Mfrc522;
using Iot.Device.Rfid;
using StoryBox.Core.Hardware;

namespace StoryBox.Hardware.Rfid;

/// <summary>
/// MFRC522 on SPI0. Before each read the antenna is switched off and on again, so a card that was
/// already selected returns to IDLE and answers again (otherwise it would look removed).
/// </summary>
internal sealed class Mfrc522RfidReader : IRfidReader, IDisposable
{
    private static readonly TimeSpan ReadTimeout = TimeSpan.FromMilliseconds(60);

    private readonly MfRc522 _reader;

    public Mfrc522RfidReader(int chipSelect, int resetPin)
    {
        var spi = SpiDevice.Create(new SpiConnectionSettings(busId: 0, chipSelectLine: chipSelect)
        {
            ClockFrequency = 1_000_000,
            Mode = SpiMode.Mode0,
        });

        // Own GpioController for the reset pin (gpioController: null), disposed together with the reader.
        _reader = new MfRc522(spi, resetPin, gpioController: null, shouldDispose: true);
        Version = _reader.Version.ToString();
    }

    public string Version { get; }

    public string? ReadCardUid()
    {
        _reader.Enabled = false;
        _reader.Enabled = true;

        if (!_reader.ListenToCardIso14443TypeA(out Data106kbpsTypeA card, ReadTimeout))
        {
            return null;
        }

        return Convert.ToHexString(card.NfcId);
    }

    public void Dispose() => _reader.Dispose();
}
