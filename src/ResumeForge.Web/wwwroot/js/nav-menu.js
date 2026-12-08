// Closes the mobile nav menu when a link in it is tapped. Replaces the template's inline onclick,
// which the Content Security Policy (script-src 'self') blocks. A delegated listener on the document
// keeps working after Blazor's enhanced navigation re-renders the menu.
document.addEventListener('click', (event) => {
    if (event.target instanceof Element && event.target.closest('.nav-scrollable')) {
        const toggler = document.querySelector('.navbar-toggler');
        if (toggler?.checked) {
            toggler.checked = false;
        }
    }
});
