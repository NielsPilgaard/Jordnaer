// Blazor's enhanced navigation removes elements it did not render, including the Kupro feedback widget.
// Run the embed script again when that happens; it replaces any earlier widget.
Blazor.addEventListener('enhancedload', () => {
    if (document.querySelector('[data-kupro-feedback]')) {
        return;
    }

    const embed = document.getElementById('kupro-feedback-embed');
    if (!embed) {
        return;
    }

    // A cloned script does not execute, so create a new one.
    const script = document.createElement('script');
    script.src = embed.src;
    script.dataset.key = embed.dataset.key;
    script.onload = () => script.remove();
    document.body.append(script);
});
