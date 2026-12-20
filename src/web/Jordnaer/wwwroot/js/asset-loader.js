// Loads scripts and stylesheets the first time a component needs them
window.assetLoader = {
    assets: new Map(), // URL -> { element, promise }
    timeoutMilliseconds: 15000,
    // Fingerprinted URLs of local assets, set on this script's tag in App.razor
    urls: { ...document.currentScript?.dataset },

    /**
     * Resolves when everything is loaded. Safe to call from several components at once.
     * @param {Array<{url: string, integrity?: string}>} stylesheets
     * @param {Array<{url: string, integrity?: string}>} scripts - Run in the given order
     */
    load: async function (stylesheets, scripts) {
        const loadScripts = async () => {
            for (const script of scripts) {
                await this.loadElement('script', script);
            }
        };

        await Promise.all([
            ...stylesheets.map(stylesheet => this.loadElement('link', stylesheet)),
            loadScripts()
        ]);
    },

    loadElement: function (tagName, { url, integrity }) {
        const existing = this.assets.get(url);

        // Blazor's enhanced navigation can remove stylesheets it did not add. Scripts keep working when removed.
        if (existing && (tagName === 'script' || existing.element.isConnected)) {
            return existing.promise;
        }

        const element = document.createElement(tagName);
        if (integrity) {
            element.integrity = integrity;
            element.crossOrigin = 'anonymous';
        }

        const promise = new Promise((resolve, reject) => {
            const fail = reason => {
                clearTimeout(timeout);
                element.onload = element.onerror = null;
                // Forget the failure, so the next call tries again
                if (this.assets.get(url)?.element === element) {
                    this.assets.delete(url);
                }
                element.remove();
                reject(new Error(`Could not load ${url}: ${reason}`));
            };
            // A stalled connection fires neither onload nor onerror
            const timeout = setTimeout(() => fail('timed out'), this.timeoutMilliseconds);
            element.onload = () => {
                clearTimeout(timeout);
                resolve();
            };
            element.onerror = () => fail('failed');
        });
        this.assets.set(url, { element, promise });

        if (tagName === 'link') {
            element.rel = 'stylesheet';
            element.href = url;
        } else {
            element.src = url;
        }
        document.head.appendChild(element);

        return promise;
    }
};
