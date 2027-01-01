(() => {
    const retryIntervalMilliseconds = 5000;

    const startReconnectionProcess = () => {
        let isCanceled = false;

        (async () => {
            while(true) {
                await new Promise(resolve => setTimeout(resolve, retryIntervalMilliseconds));

                if (isCanceled) {
                    return;
                }

                try {
                    const result = await Blazor.reconnect();
                    if (!result) {
                        // The server was reached, but the connection was rejected; reload the page.
                        location.reload();
                        return;
                    }

                    // Successfully reconnected to the server.
                    return;
                } catch (exception) {
                }
            }
        })();

        return {
            cancel: () => {
                isCanceled = true;
            }
        };
    };

    let currentReconnectionProcess = null;

    // A call to .NET never finishes when the connection is down or gets lost, so scripts have to watch it themselves
    let reportLost;
    let reportRestored;
    const connection = window.blazorConnection = {
        isUp: true,
        lost: new Promise(resolve => reportLost = resolve),
        restored: Promise.resolve()
    };

    Blazor.start({
        circuit: {
            reconnectionHandler: {
                onConnectionDown: () => {
                    if (connection.isUp) {
                        connection.isUp = false;
                        connection.restored = new Promise(resolve => reportRestored = resolve);
                        reportLost();
                    }

                    currentReconnectionProcess ??= startReconnectionProcess();
                },
                onConnectionUp: () => {
                    if (!connection.isUp) {
                        connection.isUp = true;
                        connection.lost = new Promise(resolve => reportLost = resolve);
                        reportRestored();
                    }

                    currentReconnectionProcess?.cancel();
                    currentReconnectionProcess = null;
                }
            }
        }
    });
})();