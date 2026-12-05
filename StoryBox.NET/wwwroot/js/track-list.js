// Scrolls the track list (not the page) so that the current track is in the middle.
export function scrollToCurrent(id) {
    const row = document.getElementById(id);
    const list = row?.closest('.track-list');
    if (list) {
        list.scrollTop = row.offsetTop - (list.clientHeight - row.clientHeight) / 2;
    }
}
