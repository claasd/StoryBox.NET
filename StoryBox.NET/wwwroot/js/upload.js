// Uploads files one after another via plain HTTP PUT (much faster than Blazor's SignalR stream)
// and reports progress to the .NET component.

const states = new WeakMap();
const progressIntervalMs = 250;

export function init(input, dotnet) {
    input.addEventListener('change', () => {
        const files = Array.from(input.files).map(f => ({ name: f.name, size: f.size }));
        dotnet.invokeMethodAsync('FilesSelected', files);
    });
}

export function open(input) {
    input.value = '';
    input.click();
}

// Returns immediately (Blazor JS calls time out after 1 minute); completion is reported via 'UploadFinished'.
export function upload(input, baseUrl, overwrite, dotnet) {
    run(input, baseUrl, overwrite, dotnet);
}

async function run(input, baseUrl, overwrite, dotnet) {
    const state = { cancelled: false, xhr: null };
    states.set(input, state);

    const files = Array.from(input.files);
    for (let i = 0; i < files.length; i++) {
        const result = state.cancelled
            ? { status: 0, message: 'aborted' }
            : await send(files[i], `${baseUrl}/${encodeURIComponent(files[i].name)}?overwrite=${overwrite}`, i, state, dotnet);
        await dotnet.invokeMethodAsync('FileCompleted', i, result.status, result.message);
    }

    await dotnet.invokeMethodAsync('UploadFinished');
}

export function cancel(input) {
    const state = states.get(input);
    if (state) {
        state.cancelled = true;
        state.xhr?.abort();
    }
}

function send(file, url, index, state, dotnet) {
    return new Promise(resolve => {
        const xhr = new XMLHttpRequest();
        state.xhr = xhr;
        let lastReport = 0;

        xhr.upload.onprogress = e => {
            const now = Date.now();
            if (now - lastReport >= progressIntervalMs) {
                lastReport = now;
                dotnet.invokeMethodAsync('FileProgress', index, e.loaded);
            }
        };
        xhr.onload = () => resolve({ status: xhr.status, message: xhr.responseText });
        // Codes, translated by the .NET component.
        xhr.onerror = () => resolve({ status: 0, message: 'network' });
        xhr.onabort = () => resolve({ status: 0, message: 'aborted' });

        xhr.open('PUT', url);
        xhr.setRequestHeader('Content-Type', 'application/octet-stream');
        xhr.send(file);
    });
}
