// ================================================================
//  product-card.js  —  ToXic shop
//  Підтримка групування атрибутів: photo | color | text
// ================================================================

window.ProductCard = (function () {

    function esc(s) {
        if (!s) return '';
        return String(s)
            .replace(/&/g, '&amp;')
            .replace(/</g, '&lt;')
            .replace(/>/g, '&gt;')
            .replace(/"/g, '&quot;');
    }

    function fmtPrice(p) {
        if (p == null) return '—';
        return Number(p).toLocaleString('uk-UA', {
            minimumFractionDigits: 0,
            maximumFractionDigits: 2
        });
    }

    // Приймає весь об'єкт варіанта
    function formatDesc(v) {
        if (!v) return '';
        // Пріоритет — вже відфільтровані IsGrouping атрибути
        if (v.attributes?.length)
            return v.attributes.map(a => esc(a.value)).join(' · ');
        // Fallback — AttributesCache (якщо Include не було)
        try {
            const attrs = JSON.parse(v.shortDesc || '[]');
            if (!Array.isArray(attrs) || !attrs.length) return '';
            return attrs.map(a => esc(a.Value)).join(' · ');
        } catch {
            return esc(v.shortDesc || '');
        }
    }

    // ── Групування варіантів по атрибутах ────────────────────────────────
    function groupVariantsByAttrs(variants) {
        const attrMap = new Map();

        variants.forEach((v, vi) => {
            (v.attributes || []).forEach(a => {
                if (!attrMap.has(a.attributeID)) {
                    attrMap.set(a.attributeID, {
                        attributeID: a.attributeID,
                        name: a.name,
                        displayType: a.displayType,
                        options: new Map()
                    });
                }
                const attr = attrMap.get(a.attributeID);
                if (!attr.options.has(a.optionID)) {
                    attr.options.set(a.optionID, {
                        optionID: a.optionID,
                        value: a.value,
                        colorHex: a.colorHex,
                        variantIdxs: []
                    });
                }
                attr.options.get(a.optionID).variantIdxs.push(vi);
            });
        });

        return attrMap;
    }

    function findVariantIdx(variants, selectedOptions) {
        return variants.findIndex(v =>
            Object.entries(selectedOptions).every(([attrId, optId]) =>
                v.attributes?.some(a =>
                    a.attributeID === +attrId && a.optionID === +optId
                )
            )
        );
    }

    // ── Побудова картки ──────────────────────────────────────────────────
    function build(p) {
        const v = p.variants?.[0];
        console.log('build variant:', v?.variantID, v?.stockQuantity);
        if (!v) return '';

        const cardId = `pc-${p.productID}-${Math.random().toString(36).slice(2, 6)}`;
        const price = v.discountPrice ?? v.price;
        const isSale = v.discountPrice != null;
        const isNew = p.isNew && !isSale;

        const badge = isSale
            ? `<span class="pc-badge badge bg-danger">АКЦІЯ</span>`
            : isNew
                ? `<span class="pc-badge badge bg-primary">НОВИНКА</span>`
                : '';

        const oldPrice = isSale
            ? `<span class="pc-price-old text-muted text-decoration-line-through small">${fmtPrice(v.price)} ₴</span>`
            : '';

        const initSelected = {};
        (v.attributes || []).forEach(a => { initSelected[a.attributeID] = a.optionID; });

        return `
        <div class="pc card border"
             id="${cardId}"
             data-product='${JSON.stringify(p).replace(/'/g, "&#39;")}'
             data-selected='${JSON.stringify(initSelected)}'
             onclick="window.location='/Shop/Product/${p.productID}'"
             style="cursor:pointer">

            <div class="pc-img-wrap position-relative overflow-hidden">
                <div class="pc-img-track d-flex h-100" id="${cardId}-imgs">
                    ${buildImages(v.images)}
                </div>
                ${badge}
            </div>

            <div class="card-body d-flex flex-column p-3 gap-2">
                <div class="pc-name fw-semibold lh-sm">${esc(p.name)}</div>
                <div class="pc-desc text-muted small text-truncate" id="${cardId}-desc">${formatDesc(v)}</div>

                ${buildAttrSwitchers(p.variants, cardId)}

                <div class="d-flex align-items-center gap-2 mt-auto pt-1">
                    <span class="pc-price fw-bold fs-6" id="${cardId}-price">${fmtPrice(price)} ₴</span>
                    <span id="${cardId}-old">${oldPrice}</span>
                </div>

                <button class="btn btn-sm w-100 pc-cart-btn fw-semibold"
                        onclick="event.stopPropagation();ProductCard.addToCart(event,${p.productID},${v.variantID},${v.stockQuantity ?? 0})">
                    <i class="bi bi-cart-plus me-1"></i>В кошик
                </button>
            </div>
        </div>`;
    }

    // ── Перемикачі атрибутів ─────────────────────────────────────────────
    function buildAttrSwitchers(variants, cardId) {
        if (!variants?.length) return '';
        const attrMap = groupVariantsByAttrs(variants);
        if (!attrMap.size) return '';

        // Початковий вибір — перший варіант
        const initSelected = {};
        (variants[0]?.attributes || []).forEach(a => { initSelected[a.attributeID] = a.optionID; });

        let html = '<div class="pc-attrs d-flex flex-column gap-1">';

        attrMap.forEach(attr => {
            html += `<div class="pc-attr-row d-flex flex-wrap gap-1 align-items-center">`;

            attr.options.forEach(opt => {
                const isActive = opt.variantIdxs.includes(0);
                // Перевіряємо наявність з урахуванням дефолтного вибору ІНШИХ атрибутів
                const hasStock = opt.variantIdxs.some(vi => {
                    const v = variants[vi];
                    const matchesOthers = Object.entries(initSelected).every(([sAttrId, sOptId]) => {
                        if (+sAttrId === attr.attributeID) return true;
                        return v.attributes?.some(a =>
                            a.attributeID === +sAttrId && a.optionID === +sOptId
                        );
                    });
                    return matchesOthers && (v.stockQuantity ?? 0) > 0;
                });
                const titleText = esc(opt.value) + (!hasStock ? ' (немає в наявності)' : '');
                const onclick = `event.stopPropagation();ProductCard.selectAttr('${cardId}',${attr.attributeID},${opt.optionID})`;

                if (attr.displayType === 'color') {
                    html += `
                    <div class="pc-swatch ${isActive ? 'active' : ''} ${!hasStock ? 'pc-disabled' : ''}"
                         style="background:${esc(opt.colorHex || '#ccc')}"
                         data-attr="${attr.attributeID}" data-opt="${opt.optionID}"
                         title="${titleText}"
                         onclick="${onclick}">
                    </div>`;

                } else if (attr.displayType === 'photo') {
                    const vi = opt.variantIdxs[0];
                    const img = variants[vi]?.images?.find(i => i.isPrimary) || variants[vi]?.images?.[0];
                    html += `
                    <div class="pc-swatch pc-swatch-photo ${isActive ? 'active' : ''} ${!hasStock ? 'pc-disabled' : ''}"
                         data-attr="${attr.attributeID}" data-opt="${opt.optionID}"
                         title="${titleText}"
                         onclick="${onclick}">
                        ${img
                            ? `<img src="${esc(img.url)}" class="w-100 h-100 object-fit-cover" alt="">`
                            : `<span class="fw-bold" style="font-size:9px">${vi + 1}</span>`
                        }
                    </div>`;

                } else {
                    html += `
                    <button class="pc-pill btn btn-sm ${isActive ? 'active' : ''} ${!hasStock ? 'pc-disabled' : ''}"
                            data-attr="${attr.attributeID}" data-opt="${opt.optionID}"
                            title="${titleText}"
                            onclick="${onclick}">
                        ${esc(opt.value)}
                    </button>`;
                }
            });

            html += `</div>`;
        });

        html += `</div>`;
        return html;
    }

    // ── Вибір атрибута ───────────────────────────────────────────────────
    function selectAttr(cardId, attrId, optId) {
        const card = document.getElementById(cardId);
        if (!card) return;

        const p = JSON.parse(card.dataset.product.replace(/&#39;/g, "'"));
        const selected = JSON.parse(card.dataset.selected || '{}');

        selected[attrId] = optId;
        card.dataset.selected = JSON.stringify(selected);

        // Активний стан поточного атрибута
        card.querySelectorAll(`[data-attr="${attrId}"]`).forEach(el =>
            el.classList.toggle('active', +el.dataset.opt === optId)
        );

        // Оновлюємо візуальну доступність інших атрибутів
        const attrMap = groupVariantsByAttrs(p.variants);
        attrMap.forEach((attr, aId) => {
            if (aId === attrId) return;
            attr.options.forEach(opt => {
                const hasStock = opt.variantIdxs.some(vi => {
                    const v = p.variants[vi];
                    return Object.entries(selected).every(([sAttrId, sOptId]) => {
                        if (+sAttrId === aId) return true;
                        return v.attributes?.some(a =>
                            a.attributeID === +sAttrId && a.optionID === +sOptId
                        );
                    }) && (v.stockQuantity ?? 0) > 0;
                });
                card.querySelectorAll(`[data-attr="${aId}"][data-opt="${opt.optionID}"]`)
                    .forEach(el => el.classList.toggle('pc-disabled', !hasStock));
            });
        });


        const vi = findVariantIdx(p.variants, selected);
        const v = vi >= 0 ? p.variants[vi] : null;
        if (!v) return;

        // Фото
        document.getElementById(`${cardId}-imgs`).innerHTML = buildImages(v.images);

        // Ціна
        const price = v.discountPrice ?? v.price;
        const oldPrice = v.discountPrice != null
            ? `<span class="pc-price-old text-muted text-decoration-line-through small">${fmtPrice(v.price)} ₴</span>`
            : '';
        document.getElementById(`${cardId}-price`).textContent = `${fmtPrice(price)} ₴`;
        document.getElementById(`${cardId}-old`).innerHTML = oldPrice;

        // Опис
        const descEl = document.getElementById(`${cardId}-desc`);
        if (descEl) {
            const desc = formatDesc(v);
            descEl.textContent = desc;
            descEl.style.display = desc ? '' : 'none';
        }

        // Кнопка кошика
        const btn = card.querySelector('.pc-cart-btn');
        if (!btn) return;
        btn.setAttribute('onclick',
            `event.stopPropagation();ProductCard.addToCart(event,${p.productID},${v.variantID},${v.stockQuantity ?? 0})`);
        if ((v.stockQuantity ?? 0) === 0) {
            btn.disabled = true;
            btn.innerHTML = '<i class="bi bi-x-circle me-1"></i>Немає в наявності';
        } else {
            btn.disabled = false;
            btn.innerHTML = '<i class="bi bi-cart-plus me-1"></i>В кошик';
        }
    }

    // ── Зображення ───────────────────────────────────────────────────────
    function buildImages(images) {
        if (!images?.length)
            return `<div class="w-100 h-100 d-flex align-items-center justify-content-center fs-1 text-muted">
                        <i class="bi bi-image"></i>
                    </div>`;
        return images.map(img =>
            `<img class="pc-img-slide object-fit-cover flex-shrink-0"
                  style="min-width:100%;height:100%"
                  src="${esc(img.url)}" alt="" loading="lazy">`
        ).join('');
    }

    // ── Скелетон ─────────────────────────────────────────────────────────
    function skeleton() {
        return `
        <div class="pc-skeleton card border overflow-hidden flex-shrink-0">
            <div class="placeholder-glow">
                <span class="placeholder w-100 d-block" style="height:200px"></span>
            </div>
            <div class="card-body d-flex flex-column gap-2 p-3">
                <span class="placeholder col-10 rounded"></span>
                <span class="placeholder col-7 rounded"></span>
                <div class="d-flex gap-1">
                    <span class="placeholder rounded" style="width:26px;height:26px;border-radius:50%!important"></span>
                    <span class="placeholder rounded" style="width:26px;height:26px;border-radius:50%!important"></span>
                    <span class="placeholder rounded" style="width:26px;height:26px;border-radius:50%!important"></span>
                </div>
                <span class="placeholder col-5 rounded" style="height:20px"></span>
                <span class="placeholder w-100 rounded" style="height:32px"></span>
            </div>
        </div>`;
    }

    // ── Рендер каруселі ──────────────────────────────────────────────────
    function renderCarousel(containerId, products) {
        const el = document.getElementById(containerId);
        if (!el) return;
        if (!products?.length) {
            el.closest('.products-section')?.remove();
            return;
        }
        el.innerHTML = products.map(build).join('');
    }

    // ── Кошик ────────────────────────────────────────────────────────────
    function addToCart(e, productId, variantId, stock) {
        e.preventDefault();
        e.stopPropagation();

        if ((stock ?? 0) === 0) return;

        let cart = [];
        try { cart = JSON.parse(localStorage.getItem('toxic-cart') || '[]'); } catch { }

        const idx = cart.findIndex(i => i.variantID === variantId);
        if (idx >= 0) cart[idx].qty++;
        else cart.push({ productID: productId, variantID: variantId, qty: 1 });

        localStorage.setItem('toxic-cart', JSON.stringify(cart));
        window.ToxicCart?.updateBadge();

        const btn = e.currentTarget;
        const orig = btn.innerHTML;
        btn.innerHTML = '<i class="bi bi-check-lg me-1"></i>Додано!';
        btn.style.background = '#16a34a';
        setTimeout(() => {
            btn.innerHTML = orig;
            btn.style.background = '';
        }, 1200);
    }

    return { build, skeleton, renderCarousel, selectAttr, addToCart };

})();