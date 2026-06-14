// ================================================================
//  chat-widget.js  —  ToXic shop
//  AI чат-помічник з tool calling, localStorage, картками товарів
// ================================================================

(function () {
    'use strict';

    const STORAGE_KEY = 'toxic-chat-history';
    const MAX_MESSAGES = 100;
    const TTL_MS = 24 * 60 * 60 * 1000; // 1 доба

    const WELCOME_MSG = 'Привіт! 👋 Я помічник ToXic Shop.\nРозкажіть про вашого улюбленця — я допоможу підібрати найкращі товари 🐾';

    const SUGGESTIONS = [
        '🐶 Підібрати корм для собаки',
        '🐱 Іграшки для кота',
        '🧥 Одяг для маленьких порід',
        '💊 Є у вас вітаміни для тварин?',
    ];

    // ── Стан ────────────────────────────────────────────────────
    let isOpen = false;
    let isLoading = false;
    let history = [];   // { role, content, products? }

    // ── Ініціалізація ────────────────────────────────────────────
    document.addEventListener('DOMContentLoaded', init);

    function init() {
        injectHTML();
        loadHistory();
        bindEvents();
        renderMessages();
    }

    // ── HTML ─────────────────────────────────────────────────────
    function injectHTML() {
        const el = document.createElement('div');
        el.innerHTML = `
        <button class="cw-toggle" id="cwToggle" aria-label="Чат з AI">
            <i class="bi bi-stars"></i>
        </button>

        <div class="cw-window cw-hidden" id="cwWindow">
            <div class="cw-header">
                <div class="cw-header-avatar">🐾</div>
                <div class="cw-header-info">
                    <div class="cw-header-name">ToXic AI Помічник</div>
                    <div class="cw-header-status">
                        <span class="cw-status-dot"></span> Онлайн
                    </div>
                </div>
                <div class="cw-header-actions">
                    <button class="cw-header-btn" id="cwClearBtn" title="Новий чат">
                        <i class="bi bi-arrow-counterclockwise"></i>
                    </button>
                    <button class="cw-header-btn" id="cwCloseBtn" title="Закрити">
                        <i class="bi bi-x-lg"></i>
                    </button>
                </div>
            </div>

            <div class="cw-messages" id="cwMessages"></div>

            <div class="cw-footer">
                <div class="cw-input-wrap">
                    <textarea class="cw-input" id="cwInput"
                              placeholder="Напишіть повідомлення..."
                              rows="1"></textarea>
                    <button class="cw-send-btn" id="cwSendBtn">
                        <i class="bi bi-send-fill"></i>
                    </button>
                </div>
            </div>
        </div>`;
        document.body.appendChild(el);
    }

    function bindEvents() {
        document.getElementById('cwToggle').addEventListener('click', toggleChat);
        document.getElementById('cwCloseBtn').addEventListener('click', closeChat);
        document.getElementById('cwClearBtn').addEventListener('click', clearChat);
        document.getElementById('cwSendBtn').addEventListener('click', sendMessage);

        const input = document.getElementById('cwInput');
        input.addEventListener('keydown', e => {
            if (e.key === 'Enter' && !e.shiftKey) {
                e.preventDefault();
                sendMessage();
            }
        });
        // Авторесайз textarea
        input.addEventListener('input', () => {
            input.style.height = 'auto';
            input.style.height = Math.min(input.scrollHeight, 100) + 'px';
        });
    }

    // ── Відкрити/закрити ─────────────────────────────────────────
    function toggleChat() {
        isOpen ? closeChat() : openChat();
    }

    function openChat() {
        isOpen = true;
        document.getElementById('cwWindow').classList.remove('cw-hidden');
        document.getElementById('cwInput').focus();
        scrollToBottom();
    }

    function closeChat() {
        isOpen = false;
        document.getElementById('cwWindow').classList.add('cw-hidden');
    }

    function clearChat() {
        if (!confirm('Почати новий чат? Поточна історія буде видалена.')) return;
        history = [];
        saveHistory();
        renderMessages();
    }

    // ── LocalStorage ─────────────────────────────────────────────
    function loadHistory() {
        try {
            const raw = localStorage.getItem(STORAGE_KEY);
            if (!raw) return;
            const data = JSON.parse(raw);
            // Перевіряємо TTL
            if (Date.now() - (data.ts || 0) > TTL_MS) {
                localStorage.removeItem(STORAGE_KEY);
                return;
            }
            history = data.messages || [];
        } catch { history = []; }
    }

    function saveHistory() {
        try {
            const trimmed = history.slice(-MAX_MESSAGES);
            history = trimmed;
            localStorage.setItem(STORAGE_KEY, JSON.stringify({
                ts: Date.now(),
                messages: trimmed
            }));
        } catch { }
    }

    // ── Рендер ───────────────────────────────────────────────────
    function renderMessages() {
        const container = document.getElementById('cwMessages');

        if (!history.length) {
            container.innerHTML = `
    <div class="cw-msg cw-msg--ai">
        <div class="cw-msg-avatar">🐾</div>
        <div>
            <div class="cw-msg-bubble">${escHtml(WELCOME_MSG).replace(/\n/g, '<br>')}</div>
            <div class="cw-suggestions" id="cwSuggestions"></div>
        </div>
    </div>`;

            // Додаємо кнопки через JS а не через innerHTML щоб уникнути проблем з лапками
            const sugWrap = document.getElementById('cwSuggestions');
            SUGGESTIONS.forEach(function (s) {
                const btn = document.createElement('button');
                btn.className = 'cw-suggestion';
                btn.textContent = s;
                btn.addEventListener('click', function () { sendMessage(s); });
                sugWrap.appendChild(btn);
            });
            return;
        }

        container.innerHTML = history.map(msg => renderMessage(msg)).join('');
        scrollToBottom();
    }

    function renderMessage(msg) {
        if (msg.role === 'user') {
            return `<div class="cw-msg cw-msg--user">
                <div class="cw-msg-bubble">${escHtml(msg.content).replace(/\n/g, '<br>')}</div>
            </div>`;
        }

        // AI повідомлення
        let html = `<div class="cw-msg cw-msg--ai">
            <div class="cw-msg-avatar">🐾</div>
            <div>
                <div class="cw-msg-bubble">${escHtml(msg.content).replace(/\n/g, '<br>')}</div>`;

        // Картки товарів
        if (msg.products?.length) {
            html += `<div class="cw-products">`;
            msg.products.forEach(p => {
                const imgHtml = p.imageUrl
                    ? `<img class="cw-product-img" src="${escHtml(p.imageUrl)}" alt="${escHtml(p.name)}">`
                    : `<div class="cw-product-img cw-product-img--empty"><i class="bi bi-image"></i></div>`;
                const cartDisabled = p.stock === 0 ? 'disabled' : '';
                const cartTitle = p.stock === 0 ? 'Немає в наявності' : 'В кошик';
                html += `
                <div class="cw-product-card" onclick="window.location='${escHtml(p.url)}'">
                    ${imgHtml}
                    <div class="cw-product-info">
                        <div class="cw-product-name">${escHtml(p.name)}</div>
                        <div class="cw-product-meta">${escHtml(p.category)}${p.attrsDesc ? ' · ' + escHtml(p.attrsDesc) : ''}</div>
                    </div>
                    <div class="cw-product-right">
                        <div class="cw-product-price">${fmtPrice(p.price)} ₴</div>
                        <button class="cw-product-cart-btn" ${cartDisabled}
                                title="${cartTitle}"
                                onclick="event.stopPropagation();cwAddToCart(${p.variantID},${p.productID},${p.stock},this)">
                            <i class="bi bi-cart-plus"></i>
                        </button>
                    </div>
                </div>`;
            });
            html += `</div>`;
        }

        html += `</div></div>`;
        return html;
    }

    function appendTypingIndicator() {
        const container = document.getElementById('cwMessages');
        const el = document.createElement('div');
        el.className = 'cw-msg cw-msg--ai';
        el.id = 'cwTyping';
        el.innerHTML = `
        <div class="cw-msg-avatar">🐾</div>
        <div class="cw-typing">
            <span></span><span></span><span></span>
        </div>`;
        container.appendChild(el);
        scrollToBottom();
    }

    function removeTypingIndicator() {
        document.getElementById('cwTyping')?.remove();
    }

    function scrollToBottom() {
        const container = document.getElementById('cwMessages');
        if (container) container.scrollTop = container.scrollHeight;
    }

    // ── Відправка ────────────────────────────────────────────────
    async function sendMessage(text) {
        const input = document.getElementById('cwInput');
        const msg = typeof text === 'string' ? text : input.value.trim();
        if (!msg || isLoading) return;

        // Очищаємо інпут
        input.value = '';
        input.style.height = 'auto';

        // Додаємо повідомлення користувача
        history.push({ role: 'user', content: msg });
        saveHistory();
        renderMessages();

        // Показуємо typing
        isLoading = true;
        document.getElementById('cwSendBtn').disabled = true;
        appendTypingIndicator();

        try {
            const resp = await fetch('/ChatWidget/Send', {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({
                    message: msg,
                    history: history
                        .slice(-40)
                        .filter(m => m.role !== 'products')
                        .map(m => ({ role: m.role, content: m.content }))
                })
            });
            const data = await resp.json();

            removeTypingIndicator();

            if (data.success) {
                history.push({
                    role: 'assistant',
                    content: data.text,
                    products: data.products || null
                });
            } else {
                history.push({
                    role: 'assistant',
                    content: 'Вибачте, сталася помилка. Спробуйте ще раз.'
                });
            }

            saveHistory();
            renderMessages();

        } catch {
            removeTypingIndicator();
            history.push({
                role: 'assistant',
                content: 'Помилка з\'єднання. Перевірте інтернет і спробуйте ще раз.'
            });
            saveHistory();
            renderMessages();
        } finally {
            isLoading = false;
            document.getElementById('cwSendBtn').disabled = false;
            document.getElementById('cwInput').focus();
        }
    }

    // ── В кошик ──────────────────────────────────────────────────
    function cwAddToCart(variantId, productId, stock, btn) {
        if (stock === 0) return;
        let cart = [];
        try { cart = JSON.parse(localStorage.getItem('toxic-cart') || '[]'); } catch { }
        const idx = cart.findIndex(i => i.variantID === variantId);
        if (idx >= 0) cart[idx].qty++;
        else cart.push({ productID: productId, variantID: variantId, qty: 1 });
        localStorage.setItem('toxic-cart', JSON.stringify(cart));
        window.ToxicCart?.updateBadge();
        btn.innerHTML = '<i class="bi bi-check-lg"></i>';
        btn.style.background = '#16a34a';
        setTimeout(() => {
            btn.innerHTML = '<i class="bi bi-cart-plus"></i>';
            btn.style.background = '';
        }, 1400);
    }

    // ── Швидкі підказки ──────────────────────────────────────────
    window.cwQuickSend = function (text) { sendMessage(text); };

    // ── Helpers ──────────────────────────────────────────────────
    function escHtml(s) {
        if (!s) return '';
        return String(s)
            .replace(/&/g, '&amp;').replace(/</g, '&lt;')
            .replace(/>/g, '&gt;').replace(/"/g, '&quot;');
    }

    function fmtPrice(p) {
        if (p == null) return '—';
        return Number(p).toLocaleString('uk-UA', { minimumFractionDigits: 0, maximumFractionDigits: 2 });
    }

    window.cwAddToCart = cwAddToCart;
})();