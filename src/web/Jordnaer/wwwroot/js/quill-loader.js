// Lazy loader for Quill.js and dependencies
window.QuillLoader = {
    async ensureLoaded() {
        await assetLoader.load(
            [
                { url: 'https://cdn.quilljs.com/1.3.6/quill.snow.css' },
                { url: 'https://cdn.quilljs.com/1.3.6/quill.bubble.css' }
            ],
            [
                { url: 'https://cdn.quilljs.com/1.3.6/quill.js' },
                { url: '/_content/WYSIWYGTextEditor/quill-blot-formatter.min.js' },
                { url: '/_content/WYSIWYGTextEditor/BlazorQuill.js' }
            ]);
    },

    // Waits up to 5 seconds, because the editor may still be loading
    async focusEditor() {
        for (let attempt = 0; attempt < 50; attempt++) {
            const editor = document.querySelector('.ql-editor');
            if (editor) {
                editor.focus();
                return;
            }
            await new Promise(resolve => setTimeout(resolve, 100));
        }
    }
};
