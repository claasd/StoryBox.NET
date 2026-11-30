// Plays a short audio preview in the browser (e.g. a startup jingle on the settings page).
// Only one preview at a time: a new one stops the previous one.

let current = null;

export function play(url) {
    if (current) {
        current.pause();
    }

    current = new Audio(url);
    current.play();
}

export function stop() {
    if (current) {
        current.pause();
        current = null;
    }
}
