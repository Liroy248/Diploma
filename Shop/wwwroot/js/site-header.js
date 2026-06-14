// ================================================================
//  site-header.js  —  ToXic shop
//  Залежності: jQuery (вже підключений через Bootstrap)
// ================================================================

(function () {
    'use strict';

    const THEME_KEY = 'toxic-theme';
    const SEARCH_DELAY = 350;

    //  ТЕМА
    function getSystemTheme() {
        return window.matchMedia('(prefers-color-scheme: dark)').matches ? 'dark' : 'light';
    }

    function applyTheme(theme) {
        if (theme === 'dark') {
            document.documentElement.setAttribute('data-theme', 'dark');
        } else {
            document.documentElement.removeAttribute('data-theme');
        }
    }

    function initTheme() {
        const saved = localStorage.getItem(THEME_KEY);
        applyTheme(saved ?? getSystemTheme());

        window.matchMedia('(prefers-color-scheme: dark)').addEventListener('change', e => {
            if (!localStorage.getItem(THEME_KEY)) {
                applyTheme(e.matches ? 'dark' : 'light');
            }
        });

        document.getElementById('themeToggle')?.addEventListener('click', () => {
            const current = document.documentElement.getAttribute('data-theme') === 'dark' ? 'dark' : 'light';
            const next = current === 'dark' ? 'light' : 'dark';
            localStorage.setItem(THEME_KEY, next);
            applyTheme(next);
        });
    }

    //  КОШИК
    function initCart() {
        updateCartBadge();
    }

    function getCartItems() {
        try {
            return JSON.parse(localStorage.getItem('toxic-cart') || '[]');
        } catch { return []; }
    }

    function updateCartBadge() {
        const items = getCartItems();
        const total = items.reduce((sum, i) => sum + (i.qty || 1), 0);
        const badge = document.getElementById('cartBadge');
        if (!badge) return;
        if (total > 0) {
            badge.textContent = total > 99 ? '99+' : total;
            badge.style.display = 'flex';
        } else {
            badge.style.display = 'none';
        }
    }

    window.ToxicCart = { updateBadge: updateCartBadge };

    //  ПОШУК
    function initSearch() {
        const input = document.getElementById('siteSearchInput');
        const dropdown = document.getElementById('searchDropdown');
        const results = document.getElementById('searchResults');
        const clearBtn = document.getElementById('searchClear');
        if (!input) return;

        let timer;
        let lastQuery = '';

        input.addEventListener('input', function () {
            const q = this.value.trim();
            clearBtn.style.display = q ? 'flex' : 'none';

            clearTimeout(timer);
            if (!q) { closeSearch(); return; }
            if (q === lastQuery) return;

            timer = setTimeout(() => {
                lastQuery = q;
                doSearch(q);
            }, SEARCH_DELAY);
        });

        clearBtn.addEventListener('click', () => {
            input.value = '';
            clearBtn.style.display = 'none';
            closeSearch();
            input.focus();
        });

        document.addEventListener('click', e => {
            if (!e.target.closest('#searchWrap')) closeSearch();
        });

        input.addEventListener('keydown', e => {
            if (e.key === 'Escape') { closeSearch(); input.blur(); }
            if (e.key === 'Enter' && input.value.trim()) {
                window.location.href = `/Shop/Search?q=${encodeURIComponent(input.value.trim())}`;
            }
        });

        async function doSearch(q) {
            dropdown.style.display = 'block';
            results.innerHTML = `<div class="sh-result-empty">
                <i class="bi bi-arrow-repeat sh-spin" style="font-size:20px;display:block;margin:0 auto 8px"></i>
                Шукаємо...
            </div>`;

            try {
                const resp = await fetch(`/Shop/SearchSuggest?q=${encodeURIComponent(q)}`);
                if (!resp.ok) throw new Error();
                const data = await resp.json();
                renderResults(q, data);
            } catch {
                results.innerHTML = `<div class="sh-result-empty">Помилка пошуку</div>`;
            }
        }

        function renderResults(q, items) {
            if (!items.length) {
                results.innerHTML = `<div class="sh-result-empty">
                    Нічого не знайдено за запитом <strong>${escHtml(q)}</strong>
                </div>`;
                return;
            }

            const html = items.slice(0, 6).map(item => `
                <a class="sh-result-item" href="/Shop/Product/${item.productID}">
                    ${item.imageUrl
                    ? `<img class="sh-result-img" src="${escHtml(item.imageUrl)}" alt="${escHtml(item.name)}">`
                    : `<div class="sh-result-img-placeholder"><i class="bi bi-image"></i></div>`
                }
                    <div style="flex:1;min-width:0">
                        <div class="sh-result-name">${highlight(escHtml(item.name), q)}</div>
                        <div class="sh-result-cat">${escHtml(item.categoryName)}</div>
                    </div>
                    <div class="sh-result-price">${formatPrice(item.minPrice)} ₴</div>
                </a>`).join('');

            results.innerHTML = html +
                `<a class="sh-result-all" href="/Shop/Search?q=${encodeURIComponent(q)}">
                    Показати всі результати <i class="bi bi-arrow-right" style="font-size:14px"></i>
                 </a>`;
        }

        function closeSearch() {
            dropdown.style.display = 'none';
            lastQuery = '';
        }

        function highlight(text, q) {
            const escaped = q.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
            return text.replace(new RegExp(`(${escaped})`, 'gi'),
                '<mark style="background:var(--sh-accent);color:var(--sh-login-color);border-radius:2px;padding:0 2px">$1</mark>');
        }
    }

    //  МЕГАМЕНЮ
    function initMegamenu() {
        const catalogBtn = document.getElementById('catalogBtn');
        const megamenu = document.getElementById('megamenu');
        const megaLeft = document.getElementById('megaLeft');
        const megaRight = document.getElementById('megaRight');
        const overlay = document.getElementById('menuOverlay');
        if (!catalogBtn) return;

        let categoriesCache = null;
        let activeParentId = null;
        let isOpen = false;

        catalogBtn.addEventListener('click', async () => {
            if (isOpen) { closeMegamenu(); return; }
            openMegamenu();
            if (!categoriesCache) await loadCategories();
        });

        overlay?.addEventListener('click', closeMegamenu);

        document.addEventListener('keydown', e => {
            if (e.key === 'Escape') closeMegamenu();
        });

        function openMegamenu() {
            isOpen = true;
            megamenu.style.display = 'flex';
            if (overlay) overlay.style.display = 'block';
            catalogBtn.setAttribute('aria-expanded', 'true');
        }

        function closeMegamenu() {
            isOpen = false;
            megamenu.style.display = 'none';
            if (overlay) overlay.style.display = 'none';
            catalogBtn.setAttribute('aria-expanded', 'false');
        }

        async function loadCategories() {
            try {
                const resp = await fetch('/Shop/GetCategoriesMenu');
                categoriesCache = await resp.json();
                renderLeft(categoriesCache);
            } catch {
                megaLeft.innerHTML = `<div class="sh-mega-loading">Помилка завантаження</div>`;
            }
        }

        function renderLeft(cats) {
            megaLeft.innerHTML = cats.map(cat => `
                <button class="sh-mega-cat-item" data-id="${cat.slug}">
                    <i class="bi bi-grid" style="font-size:16px"></i>
                    <span class="sh-mega-cat-name">${escHtml(cat.name)}</span>
                    ${cat.children?.length
                    ? `<i class="bi bi-chevron-right" style="font-size:13px;color:var(--sh-text-muted)"></i>`
                    : ''}
                </button>`).join('');

            megaLeft.querySelectorAll('.sh-mega-cat-item').forEach(btn => {
                btn.addEventListener('mouseenter', () => showSubs(+btn.dataset.id));
                btn.addEventListener('click', () => {
                    window.location.href = `/Shop/Category/${btn.dataset.id}`;
                    closeMegamenu();
                });
            });

            if (cats.length) showSubs(cats[0].categoryID);
        }

        function showSubs(parentId) {
            if (activeParentId === parentId) return;
            activeParentId = parentId;

            megaLeft.querySelectorAll('.sh-mega-cat-item').forEach(b => {
                b.classList.toggle('active', +b.dataset.id === parentId);
            });

            const cat = categoriesCache?.find(c => c.categoryID === parentId);
            if (!cat) return;

            if (!cat.children?.length) {
                megaRight.innerHTML = `
                    <div class="sh-mega-hint">
                        <i class="bi bi-folder2-open"></i>
                        Підкатегорій немає
                    </div>`;
                return;
            }

            megaRight.innerHTML = `
                <div class="sh-mega-sub-title">${escHtml(cat.name)}</div>
                <div class="sh-mega-sub-list">
                    ${cat.children.map(ch => `
                        <a class="sh-mega-sub-item" href="/Shop/Category/${ch.categoryID}">
                            <i class="bi bi-arrow-right" style="font-size:14px"></i>
                            ${escHtml(ch.name)}
                        </a>`).join('')}
                </div>`;

            megaRight.querySelectorAll('.sh-mega-sub-item').forEach(a => {
                a.addEventListener('click', closeMegamenu);
            });
        }
    }

    //  МОБІЛЬНЕ МЕНЮ
    function initMobileMenu() {
        const burger = document.getElementById('burgerBtn');
        const menu = document.getElementById('mobileMenu');
        const cats = document.getElementById('mobileCats');
        if (!burger) return;

        let isOpen = false;
        let loaded = false;

        burger.addEventListener('click', async () => {
            isOpen = !isOpen;
            menu.style.display = isOpen ? 'block' : 'none';
            burger.classList.toggle('open', isOpen);

            if (isOpen && !loaded) {
                loaded = true;
                await loadMobileCats();
            }
        });

        async function loadMobileCats() {
            try {
                const resp = await fetch('/Shop/GetCategoriesMenu');
                const data = await resp.json();
                cats.innerHTML = data.map(cat => `
                    <div class="sh-mobile-cat">
                        <a href="/Shop/Category/${cat.categoryID}" style="color:inherit;text-decoration:none">
                            ${escHtml(cat.name)}
                        </a>
                    </div>
                    ${cat.children?.length ? `
                    <div class="sh-mobile-sub">
                        ${cat.children.map(ch => `
                            <a href="/Shop/Category/${ch.categoryID}">${escHtml(ch.name)}</a>
                        `).join('')}
                    </div>` : ''}`).join('');
            } catch {  }
        }
    }

    //  HELPERS
    function escHtml(s) {
        if (!s) return '';
        return String(s)
            .replace(/&/g, '&amp;')
            .replace(/</g, '&lt;')
            .replace(/>/g, '&gt;')
            .replace(/"/g, '&quot;');
    }

    function formatPrice(p) {
        if (p == null) return '—';
        return Number(p).toLocaleString('uk-UA', {
            minimumFractionDigits: 0,
            maximumFractionDigits: 2
        });
    }

    //  INIT
    document.addEventListener('DOMContentLoaded', () => {
        initTheme();
        initCart();
        initSearch();
        initMegamenu();
        initMobileMenu();
    });

})();



/* Card dropdown */
// ================================================================
//  cart-dropdown.js — ToXic shop
// ================================================================

(function () {
    'use strict';

    function esc(s) {
        if (!s) return '';
        return String(s)
            .replace(/&/g, '&amp;').replace(/</g, '&lt;')
            .replace(/>/g, '&gt;').replace(/"/g, '&quot;');
    }

    function fmtPrice(p) {
        if (p == null) return '—';
        return Number(p).toLocaleString('uk-UA', { minimumFractionDigits: 0, maximumFractionDigits: 2 });
    }

    function getCart() {
        try { return JSON.parse(localStorage.getItem('toxic-cart') || '[]'); } catch { return []; }
    }

    function saveCart(cart) {
        localStorage.setItem('toxic-cart', JSON.stringify(cart));
        if (window.ToxicCart) ToxicCart.updateBadge();
    }

    function pluralize(n, one, few, many) {
        var m10 = n % 10, m100 = n % 100;
        if (m10 === 1 && m100 !== 11) return one;
        if (m10 >= 2 && m10 <= 4 && (m100 < 10 || m100 >= 20)) return few;
        return many;
    }

    // ── Перехоплюємо addToCart щоб оновлювати dropdown якщо він відкритий ──
    function patchProductCard() {
        if (!window.ProductCard) return;
        var orig = ProductCard.addToCart;
        ProductCard.addToCart = function (e, productId, variantId, stock) {  // ← добавь stock
            orig.call(this, e, productId, variantId, stock);
            var dd = document.getElementById('cartDropdown');
            if (dd && dd.classList.contains('is-open')) {
                window._cartRefresh && window._cartRefresh(true);
            }
        };
    }

    // ── Init ─────────────────────────────────────────────────────
    function init() {
        var cartBtn = document.querySelector('.sh-cart-btn');
        if (!cartBtn) return;

        // Обгортка
        var wrap = document.createElement('div');
        wrap.className = 'sh-cart-wrap';
        cartBtn.parentNode.insertBefore(wrap, cartBtn);
        wrap.appendChild(cartBtn);
        wrap.insertAdjacentHTML('beforeend', buildDropdownHTML());

        var dropdown = document.getElementById('cartDropdown');
        var isOpen = false;

        // ── Відкрити/закрити ──
        cartBtn.addEventListener('click', function (e) {
            e.preventDefault();
            e.stopPropagation();
            isOpen ? close() : open();
        });

        document.addEventListener('click', function (e) {
            if (isOpen && !wrap.contains(e.target)) close();
        });

        document.addEventListener('keydown', function (e) {
            if (e.key === 'Escape' && isOpen) close();
        });

        function open() {
            isOpen = true;
            dropdown.classList.add('is-open');
            refreshCart(false);
        }

        function close() {
            isOpen = false;
            dropdown.classList.remove('is-open');
        }

        // ── Swipe down to close (мобайл) ──
        var touchStartY = 0;
        var touchStarted = false;

        dropdown.addEventListener('touchstart', function (e) {
            touchStartY = e.changedTouches[0].clientY;
            touchStarted = true;
            dropdown.style.transition = 'none';
        }, { passive: true });

        dropdown.addEventListener('touchmove', function (e) {
            if (!touchStarted) return;
            var diff = e.changedTouches[0].clientY - touchStartY;
            if (diff > 0) {
                dropdown.style.transform = 'translateY(' + diff + 'px)';
            }
        }, { passive: true });

        dropdown.addEventListener('touchend', function (e) {
            if (!touchStarted) return;
            touchStarted = false;
            var diff = e.changedTouches[0].clientY - touchStartY;
            dropdown.style.transition = '';
            dropdown.style.transform = '';

            if (diff > 80) {
                close();
            }
        }, { passive: true });

        // ── Завантаження ─────────────────────────────────────────
        // silent=true: не показуємо спінер, просто тихо оновлюємо дані
        async function refreshCart(silent) {
            var cart = getCart();
            var list = document.getElementById('cartDropList');
            var footer = document.getElementById('cartDropFooter');
            var count = document.getElementById('cartDropCount');

            if (!cart.length) {
                list.innerHTML = `
                    <div class="sh-cart-empty">
                        <i class="bi bi-cart3"></i>
                        Кошик порожній
                    </div>`;
                footer.style.display = 'none';
                count.textContent = '';
                return;
            }

            if (!silent) {
                list.innerHTML = `
                    <div class="sh-cart-loading">
                        <i class="bi bi-arrow-repeat sh-spin" style="font-size:22px;display:block;margin:0 auto 8px"></i>
                        Завантаження...
                    </div>`;
            }

            try {
                var resp = await fetch('/Shop/GetCartDetails', {
                    method: 'POST',
                    headers: { 'Content-Type': 'application/json' },
                    body: JSON.stringify(cart.map(function (i) {
                        return { variantID: i.variantID, qty: i.qty || 1 };
                    }))
                });
                var items = await resp.json();
                renderItems(items);
            } catch {
                list.innerHTML = `<div class="sh-cart-empty">Помилка завантаження</div>`;
            }
        }

        window._cartRefresh = refreshCart; // ← додай це

        // ── Рендер ───────────────────────────────────────────────
        function renderItems(items) {
            var list = document.getElementById('cartDropList');
            var footer = document.getElementById('cartDropFooter');
            var count = document.getElementById('cartDropCount');
            var total = document.getElementById('cartDropTotal');

            if (!items.length) {
                list.innerHTML = `
                    <div class="sh-cart-empty">
                        <i class="bi bi-cart3"></i>
                        Кошик порожній
                    </div>`;
                footer.style.display = 'none';
                count.textContent = '';
                return;
            }

            var totalQty = items.reduce(function (s, i) { return s + i.qty; }, 0);
            var totalSum = items.reduce(function (s, i) { return s + i.price * i.qty; }, 0);

            count.textContent = totalQty + ' ' + pluralize(totalQty, 'товар', 'товари', 'товарів');

            // Зберігаємо позицію скролу
            var scrollTop = list.scrollTop;

            list.innerHTML = items.map(function (item) {
                var imgHtml = item.imageUrl
                    ? `<img class="sh-cart-item-img" src="${esc(item.imageUrl)}" alt="${esc(item.name)}">`
                    : `<div class="sh-cart-item-img-placeholder"><i class="bi bi-image"></i></div>`;

                return `
                <div class="sh-cart-item" data-variant="${item.variantID}">
                    ${imgHtml}
                    <div class="sh-cart-item-info">
                        <div class="sh-cart-item-name">${esc(item.name)}</div>
                        <div class="sh-cart-item-meta">${esc(item.sku)}</div>
                        <div class="sh-cart-item-qty">
                            <button class="sh-cart-qty-btn" data-variant="${item.variantID}" data-action="dec">
                                <i class="bi bi-dash"></i>
                            </button>
                            <span class="sh-cart-qty-val">${item.qty}</span>
                            <button class="sh-cart-qty-btn" data-variant="${item.variantID}" data-action="inc">
                                <i class="bi bi-plus"></i>
                            </button>
                        </div>
                    </div>
                    <div class="sh-cart-item-right">
                        <div class="sh-cart-item-price">${fmtPrice(item.price * item.qty)} ₴</div>
                        ${item.oldPrice != null
                        ? `<div class="sh-cart-item-old">${fmtPrice(item.oldPrice * item.qty)} ₴</div>`
                        : ''}
                        <button class="sh-cart-item-remove" data-variant="${item.variantID}" aria-label="Видалити">
                            <i class="bi bi-trash3"></i>
                        </button>
                    </div>
                </div>`;
            }).join('');

            // Відновлюємо скрол — запобігає "стрибку"
            list.scrollTop = scrollTop;

            total.textContent = fmtPrice(totalSum) + ' ₴';
            footer.style.display = 'block';

            // ── Видалення ──
            list.querySelectorAll('.sh-cart-item-remove').forEach(function (btn) {
                btn.addEventListener('click', function (e) {
                    e.stopPropagation();
                    var cart = getCart().filter(function (i) { return i.variantID !== +btn.dataset.variant; });
                    saveCart(cart);
                    refreshCart(true);
                });
            });

            // ── Зміна кількості ──
            list.querySelectorAll('.sh-cart-qty-btn').forEach(function (btn) {
                btn.addEventListener('click', function (e) {
                    e.stopPropagation();
                    var cart = getCart();
                    var idx = cart.findIndex(function (i) { return i.variantID === +btn.dataset.variant; });
                    if (idx < 0) return;

                    if (btn.dataset.action === 'inc') {
                        cart[idx].qty = (cart[idx].qty || 1) + 1;
                        saveCart(cart);
                        refreshCart(true); // silent — без спінера, без стрибка
                    } else {
                        cart[idx].qty = (cart[idx].qty || 1) - 1;
                        if (cart[idx].qty <= 0) cart.splice(idx, 1);
                        saveCart(cart);
                        refreshCart(true);
                    }
                });
            });
        }

        // Патчимо ProductCard після того як він завантажився
        if (window.ProductCard) {
            patchProductCard();
        } else {
            // ProductCard підключається пізніше — чекаємо
            var checkInterval = setInterval(function () {
                if (window.ProductCard) {
                    patchProductCard();
                    clearInterval(checkInterval);
                }
            }, 100);
        }

        // Слухаємо зміни localStorage з інших вкладок
        window.addEventListener('storage', function (e) {
            if (e.key === 'toxic-cart') {
                if (window.ToxicCart) ToxicCart.updateBadge();
                var dd = document.getElementById('cartDropdown');
                if (dd && dd.classList.contains('is-open')) refreshCart(true);
            }
        });
    }

    // ── HTML dropdown ─────────────────────────────────────────────
    function buildDropdownHTML() {
        return `
        <div class="sh-cart-dropdown" id="cartDropdown">
            <div class="sh-cart-drop-header">
                <span class="sh-cart-drop-title">Кошик</span>
                <span class="sh-cart-drop-count" id="cartDropCount"></span>
            </div>
            <div class="sh-cart-drop-list" id="cartDropList"></div>
            <div class="sh-cart-drop-footer" id="cartDropFooter" style="display:none">
                <div class="sh-cart-drop-total">
                    <span class="sh-cart-drop-total-label">Разом:</span>
                    <span class="sh-cart-drop-total-sum" id="cartDropTotal"></span>
                </div>
                <a href="/Order/Checkout" class="sh-cart-drop-btn">
                    Оформити замовлення <i class="bi bi-arrow-right ms-1"></i>
                </a>
            </div>
        </div>`;
    }

    document.addEventListener('DOMContentLoaded', init);

})();



/* Account Dropdown */
// ================================================================
//  profile-dropdown.js — ToXic shop
//  Підключати після site-header.js
// ================================================================

(function () {
    'use strict';

    function esc(s) {
        if (!s) return '';
        return String(s).replace(/&/g, '&amp;').replace(/</g, '&lt;')
            .replace(/>/g, '&gt;').replace(/"/g, '&quot;');
    }

    function getInitials(name) {
        if (!name) return '?';
        var parts = name.trim().split(/\s+/);
        if (parts.length >= 2) return (parts[0][0] + parts[1][0]).toUpperCase();
        return parts[0].substring(0, 2).toUpperCase();
    }

    function buildDropdownHTML() {
        return `
        <div class="sh-profile-dropdown" id="profileDropdown">
            <div class="sh-pd-header" id="pdHeader">
                <div class="sh-pd-avatar" id="pdAvatar">?</div>
                <div class="sh-pd-info">
                    <div class="sh-pd-name" id="pdName">...</div>
                    <div class="sh-pd-email" id="pdEmail">...</div>
                </div>
            </div>
            <div class="sh-pd-menu">
                <a href="/Account?tab=profile" class="sh-pd-item">
                    <i class="bi bi-person"></i>
                    Мій профіль
                </a>
                <a href="/Account?tab=orders" class="sh-pd-item">
                    <i class="bi bi-bag"></i>
                    Мої замовлення
                </a>
                <a href="/Account?tab=addresses" class="sh-pd-item">
                    <i class="bi bi-geo-alt"></i>
                    Мої адреси
                </a>
                <a href="/Account?tab=security" class="sh-pd-item">
                    <i class="bi bi-shield-lock"></i>
                    Безпека
                </a>
                <div class="sh-pd-divider"></div>
                <form method="post" action="/Auth/Logout" id="pdLogoutForm" style="margin:0">
                    <input type="hidden" name="__RequestVerificationToken" id="pdAntiForgery" value="">
                    <button type="submit" class="sh-pd-item sh-pd-item--danger">
                        <i class="bi bi-box-arrow-right"></i>
                        Вийти
                    </button>
                </form>
            </div>
        </div>`;
    }

    function init() {
        var btnProfile = document.getElementById('btnProfile');
        if (!btnProfile) return;

        // Замінюємо просту іконку-посилання на кнопку з dropdown
        var wrap = document.createElement('div');
        wrap.className = 'sh-profile-wrap';
        btnProfile.parentNode.insertBefore(wrap, btnProfile);

        // Нова кнопка-тогл
        var toggle = document.createElement('button');
        toggle.className = 'sh-profile-toggle';
        toggle.id = 'profileToggle';
        toggle.setAttribute('aria-label', 'Профіль');
        toggle.setAttribute('title', 'Профіль');
        toggle.innerHTML = '<i class="bi bi-person"></i>';
        wrap.appendChild(toggle);

        // Видаляємо оригінальну кнопку
        btnProfile.remove();

        // Dropdown
        wrap.insertAdjacentHTML('beforeend', buildDropdownHTML());

        var dropdown = document.getElementById('profileDropdown');
        var isOpen = false;

        // ── Antiforgery token для logout форми ──
        var tokenMeta = document.querySelector('input[name="__RequestVerificationToken"]');
        if (tokenMeta) {
            document.getElementById('pdAntiForgery').value = tokenMeta.value;
        }

        // ── Відкрити/закрити ──
        toggle.addEventListener('click', function (e) {
            e.stopPropagation();
            isOpen ? close() : open();
        });

        document.addEventListener('click', function (e) {
            if (isOpen && !wrap.contains(e.target)) close();
        });

        document.addEventListener('keydown', function (e) {
            if (e.key === 'Escape' && isOpen) close();
        });

        // Swipe down на мобайлі
        var touchStartY = 0;
        dropdown.addEventListener('touchstart', function (e) {
            touchStartY = e.changedTouches[0].clientY;
            dropdown.style.transition = 'none';
        }, { passive: true });
        dropdown.addEventListener('touchmove', function (e) {
            var diff = e.changedTouches[0].clientY - touchStartY;
            if (diff > 0) dropdown.style.transform = 'translateY(' + diff + 'px)';
        }, { passive: true });
        dropdown.addEventListener('touchend', function (e) {
            dropdown.style.transition = '';
            dropdown.style.transform = '';
            if (e.changedTouches[0].clientY - touchStartY > 80) close();
        }, { passive: true });

        function open() {
            isOpen = true;
            dropdown.classList.add('is-open');
            loadUserInfo();
        }

        function close() {
            isOpen = false;
            dropdown.classList.remove('is-open');
        }

        // ── Завантаження даних користувача ──
        var userInfoLoaded = false;

        async function loadUserInfo() {
            if (userInfoLoaded) return;
            try {
                var resp = await fetch('/Account/GetCurrentUser');
                if (!resp.ok) return;
                var user = await resp.json();
                userInfoLoaded = true;

                var fullName = [user.firstName, user.lastName].filter(Boolean).join(' ') || 'Користувач';
                var contact = user.email || user.phoneNumber || '';

                document.getElementById('pdAvatar').textContent = getInitials(fullName);
                document.getElementById('pdName').textContent = fullName;
                document.getElementById('pdEmail').textContent = contact;

                // Оновлюємо іконку toggle з першою літерою
                toggle.innerHTML = '<span style="font-size:14px;font-weight:800">'
                    + getInitials(fullName).charAt(0) + '</span>';

            } catch { /* тихо */ }
        }
    }

    document.addEventListener('DOMContentLoaded', init);

})();