(() => {
    const messagesEl = document.getElementById('messages');
    const inputEl    = document.getElementById('userInput');
    const sendBtn    = document.getElementById('sendBtn');
    const typing     = document.getElementById('typing');

    // История диалога для контекста (последние 10 сообщений)
    const history = [];
    const MAX_HISTORY = 10;

    // ── Отправка сообщения ────────────────────────────────────────────────────

    async function sendMessage() {
        const text = inputEl.value.trim();
        if (!text) return;

        appendMessage('user', text);
        history.push({ role: 'user', content: text });

        inputEl.value = '';
        inputEl.style.height = 'auto';
        setLoading(true);

        try {
            const res = await fetch('/Chat/Send', {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({
                    message: text,
                    history: history.slice(-MAX_HISTORY)
                })
            });

            const data = await res.json();

            if (!data.success) {
                appendError(data.error ?? 'Неизвестная ошибка');
                return;
            }

            appendAiResponse(data);
            history.push({ role: 'assistant', content: data.text });

            // Если пришла команда — можно обработать её здесь
            if (data.type === 'command' && data.command) {
                handleCommand(data.command);
            }

        } catch (err) {
            appendError('Ошибка соединения с сервером.');
            console.error(err);
        } finally {
            setLoading(false);
        }
    }

    // ── Обработка команды от AI ───────────────────────────────────────────────

    function handleCommand(command) {
        // Здесь добавь свою логику — пример:
        // if (command.action === 'search')   doSearch(command.params);
        // if (command.action === 'export')   doExport(command.params);
        // if (command.action === 'navigate') window.location = command.params.url;
        console.log('[AI Command]', command.action, command.params);
    }

    // ── Рендер сообщений ─────────────────────────────────────────────────────

    function appendMessage(role, text) {
        const div = document.createElement('div');
        div.className = `message ${role}`;
        div.innerHTML = `<div class="bubble">${escHtml(text)}</div>`;
        messagesEl.appendChild(div);
        scrollDown();
    }

    function appendAiResponse(data) {
        const div = document.createElement('div');
        div.className = 'message ai';

        let inner = `<div class="bubble">${escHtml(data.text)}</div>`;

        if (data.type === 'command' && data.command) {
            const cmd = data.command;
            const paramsStr = JSON.stringify(cmd.params, null, 2);
            inner += `
                <div class="cmd-badge">
                    ⚡ команда: <span class="cmd-action">${escHtml(cmd.action)}</span>
                    · уверенность: ${Math.round(cmd.confidence * 100)}%
                </div>
                <pre class="cmd-params">${escHtml(paramsStr)}</pre>`;
        }

        if (data.tokensUsed > 0)
            inner += `<div class="meta">${data.tokensUsed} tokens</div>`;

        div.innerHTML = inner;
        messagesEl.appendChild(div);
        scrollDown();
    }

    function appendError(msg) {
        const div = document.createElement('div');
        div.className = 'message ai';
        div.innerHTML = `<div class="bubble" style="color:#f87171">⚠ ${escHtml(msg)}</div>`;
        messagesEl.appendChild(div);
        scrollDown();
    }

    // ── Утилиты ───────────────────────────────────────────────────────────────

    function setLoading(on) {
        sendBtn.disabled = on;
        typing.classList.toggle('visible', on);
        if (on) scrollDown();
    }

    function scrollDown() {
        setTimeout(() => messagesEl.scrollTo({ top: messagesEl.scrollHeight, behavior: 'smooth' }), 50);
    }

    function escHtml(str) {
        return String(str)
            .replace(/&/g, '&amp;')
            .replace(/</g, '&lt;')
            .replace(/>/g, '&gt;')
            .replace(/"/g, '&quot;');
    }

    // ── Авто-ресайз textarea ──────────────────────────────────────────────────

    inputEl.addEventListener('input', () => {
        inputEl.style.height = 'auto';
        inputEl.style.height = Math.min(inputEl.scrollHeight, 130) + 'px';
    });

    // ── Ctrl+Enter / Enter ────────────────────────────────────────────────────

    inputEl.addEventListener('keydown', e => {
        if (e.key === 'Enter' && !e.shiftKey) {
            e.preventDefault();
            sendMessage();
        }
    });

    sendBtn.addEventListener('click', sendMessage);
})();
