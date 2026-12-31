// One open chat: follows the newest message, grows the message field and stays above the phone's keyboard
window.chat = {
    // component gets the text to send in SendAsync
    open: function (conversation, component) {
        const log = conversation.querySelector('.chat-log');
        const newMessagesButton = conversation.querySelector('.chat-new-messages');
        const field = conversation.querySelector('.chat-input-field');
        const sendButton = conversation.querySelector('.chat-send');
        const notSentWarning = conversation.querySelector('.chat-not-sent');

        let isAtBottom = true;
        let position = 0;
        let isShiftHeld = false;
        let newestMessage = getNewestMessage();

        function getNewestMessage() {
            const messages = log.querySelectorAll('[data-message-id]');
            return messages[messages.length - 1];
        }

        function scrollToBottom() {
            log.scrollTop = log.scrollHeight;
            isAtBottom = true;
            newMessagesButton.hidden = true;
        }

        function growField() {
            field.style.height = 'auto';
            // scrollHeight leaves out the border
            field.style.height = `${field.scrollHeight + field.offsetHeight - field.clientHeight}px`;
        }

        async function send() {
            const text = field.value;
            field.focus();
            if (!text.trim()) {
                return;
            }

            field.value = '';
            growField();

            const connection = window.blazorConnection;
            const isSent = connection.isUp && await Promise.race([
                component.invokeMethodAsync('SendAsync', text).then(() => true, () => false),
                connection.lost.then(() => false)
            ]);
            if (isSent) {
                return;
            }

            // Keep the text, along with anything typed since
            field.value = field.value ? `${text}\n${field.value}` : text;
            growField();
            notSentWarning.hidden = false;
            await connection.restored;
            notSentWarning.hidden = true;
        }

        log.addEventListener('scroll', () => {
            if (log.scrollHeight - log.scrollTop - log.clientHeight < 40) {
                isAtBottom = true;
                newMessagesButton.hidden = true;
            } else if (log.scrollTop < position) {
                // Only moving up counts. The bottom also gets further away when the keyboard makes the log lower.
                isAtBottom = false;
            }

            position = log.scrollTop;
        });

        new MutationObserver(() => {
            const previous = newestMessage;
            newestMessage = getNewestMessage();
            const isNew = newestMessage?.dataset.messageId !== previous?.dataset.messageId;

            if (isAtBottom || (isNew && newestMessage?.closest('.is-own'))) {
                scrollToBottom();
            } else if (isNew) {
                newMessagesButton.hidden = false;
            }
        }).observe(log, { childList: true, subtree: true });

        // The keyboard and a growing message field make the log lower
        new ResizeObserver(() => {
            if (isAtBottom) {
                scrollToBottom();
            }
        }).observe(log);

        newMessagesButton.addEventListener('click', () => {
            scrollToBottom();
            log.focus({ preventScroll: true });
        });

        field.addEventListener('input', growField);
        field.addEventListener('keyup', event => {
            if (event.key === 'Shift') {
                isShiftHeld = false;
            }
        });
        field.addEventListener('keydown', event => {
            if (event.key === 'Shift') {
                isShiftHeld = true;
            }

            // An iPhone also sets shiftKey when its keyboard is about to write a capital letter
            const isNewLine = event.shiftKey && isShiftHeld;
            if (event.key === 'Enter' && !isNewLine && !event.isComposing) {
                event.preventDefault();
                send();
            }
        });
        sendButton.addEventListener('click', send);

        fitAboveKeyboard(conversation);
        growField();
        scrollToBottom();

        // On a phone, focus in the field would open the keyboard. Screen readers hear who the chat is with instead.
        if (window.matchMedia('(min-width: 960px)').matches) {
            field.focus();
        } else {
            conversation.querySelector('h2').focus({ preventScroll: true });
        }
    }
};

// Phones draw the keyboard on top of the page without making the page smaller. Only visualViewport knows what is left.
function fitAboveKeyboard(conversation) {
    const viewport = window.visualViewport;
    if (!viewport) {
        return;
    }

    const listeners = new AbortController();

    function fit() {
        if (!conversation.isConnected) {
            listeners.abort();
            return;
        }

        // Zooming in also makes the visible part smaller
        if (viewport.scale > 1.01) {
            return;
        }

        document.documentElement.style.setProperty('--chat-visible-top', `${viewport.offsetTop}px`);
        document.documentElement.style.setProperty('--chat-visible-height', `${viewport.height}px`);
    }

    viewport.addEventListener('resize', fit, { signal: listeners.signal });
    viewport.addEventListener('scroll', fit, { signal: listeners.signal });
    fit();
}
