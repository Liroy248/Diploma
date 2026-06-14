// ================================================================
//  contact-modal.js — логіка модалки прив'язки контактів
// ================================================================

(function () {
    'use strict';

    var cmType = '';
    var cmStubCode = '';
    var cmResendTimer = null;

    // Читаємо antiForgery тут — не залежимо від inline скрипту сторінки
    function getAntiForgery() {
        var el = document.querySelector('input[name="__RequestVerificationToken"]');
        return el ? el.value : '';
    }

    // ── Відкрити модалку ─────────────────────────────────────────
    window.openContactModal = function (type, current) {
        cmType = type;
        cmStubCode = '';

        var titles = {
            phone: 'Змінити телефон',
            email: 'Змінити email',
            telegram: 'Підключити Telegram'
        };
        var descs = {
            phone: 'Введіть новий номер телефону. Ми надішлемо код підтвердження.',
            email: 'Введіть нову email-адресу. Ми надішлемо код підтвердження.',
            telegram: 'Введіть ваш Telegram username (без @). Ми перевіримо підключення.'
        };
        var placeholders = {
            phone: '+380 XX XXX XXXX',
            email: 'example@mail.com',
            telegram: 'username'
        };
        var labels = {
            phone: 'Новий номер телефону',
            email: 'Новий email',
            telegram: 'Telegram username'
        };

        document.getElementById('contactModalTitle').textContent = titles[type] || 'Змінити контакт';
        document.getElementById('contactModalDesc').textContent = descs[type] || '';
        document.getElementById('contactInputLabel').textContent = labels[type] || 'Новий контакт';
        document.getElementById('cmValue').placeholder = placeholders[type] || '';
        document.getElementById('cmValue').value = '';
        document.getElementById('cmCode').value = '';
        document.getElementById('cmStep1').style.display = 'block';
        document.getElementById('cmStep2').style.display = 'none';
        document.getElementById('cmStep1Err').style.display = 'none';
        document.getElementById('cmStep1Err').textContent = '';
        document.getElementById('cmCodeStatus').textContent = '';
        document.getElementById('cmCodeStatus').className = 'acc-save-msg';
        document.getElementById('cmStubHint').style.display = 'none';
        document.getElementById('cmResendBtn').style.display = 'none';

        var sendBtn = document.getElementById('cmSendBtn');
        sendBtn.disabled = false;
        sendBtn.textContent = 'Надіслати код';

        // Маска для телефону
        if (type === 'phone' && window.Inputmask) {
            Inputmask({ mask: '+380 99 999 9999', showMaskOnHover: false })
                .mask(document.getElementById('cmValue'));
        }

        document.getElementById('contactModalOverlay').style.display = 'flex';
        document.body.style.overflow = 'hidden';
        setTimeout(function () { document.getElementById('cmValue').focus(); }, 100);
    };

    window.closeContactModal = function (e) {
        if (e && e.target !== document.getElementById('contactModalOverlay')) return;
        document.getElementById('contactModalOverlay').style.display = 'none';
        document.body.style.overflow = '';
        if (cmResendTimer) clearInterval(cmResendTimer);
    };

    // ── Надіслати код ────────────────────────────────────────────
    window.cmSendCode = async function () {
        var rawValue = document.getElementById('cmValue').value;
        var value = cmType === 'phone'
            ? rawValue.replace(/\s/g, '').replace(/_/g, '')
            : rawValue.trim();

        document.getElementById('cmStep1Err').style.display = 'none';

        if (!value || value === '+380') {
            showStep1Err('Введіть значення');
            return;
        }

        var btn = document.getElementById('cmSendBtn');
        btn.disabled = true;
        btn.innerHTML = '<span class="spinner-border spinner-border-sm"></span>';

        try {
            var resp = await fetch('/Account/SendContactCode', {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({ type: cmType, value: value })
            });

            if (!resp.ok) {
                showStep1Err('Помилка сервера: ' + resp.status);
                btn.disabled = false;
                btn.textContent = 'Надіслати код';
                return;
            }

            var data = await resp.json();

            if (data.success) {
                document.getElementById('cmStep1').style.display = 'none';
                document.getElementById('cmStep2').style.display = 'block';
                startCmResendTimer(60);

                if (data.stubCode) {
                    cmStubCode = data.stubCode;
                    document.getElementById('cmStubCode').textContent = data.stubCode;
                    document.getElementById('cmStubHint').style.display = 'block';
                }
            } else {
                showStep1Err(data.error || 'Помилка надсилання');
                btn.disabled = false;
                btn.textContent = 'Надіслати код';
            }
        } catch (err) {
            showStep1Err('Помилка з\'єднання');
            btn.disabled = false;
            btn.textContent = 'Надіслати код';
        }
    };

    // ── Верифікувати код ─────────────────────────────────────────
    window.cmVerifyCode = async function () {
        var code = document.getElementById('cmCode').value.trim();
        var rawValue = document.getElementById('cmValue').value;
        var value = cmType === 'phone'
            ? rawValue.replace(/\s/g, '').replace(/_/g, '')
            : rawValue.trim();
        var statusEl = document.getElementById('cmCodeStatus');

        if (code.length !== 6) return;

        statusEl.textContent = 'Перевіряємо...';
        statusEl.className = 'acc-save-msg';

        try {
            var resp = await fetch('/Account/VerifyContactCode', {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({ type: cmType, value: value, code: code })
            });

            var data = await resp.json();

            if (data.success) {
                statusEl.textContent = '✓ Підтверджено! Оновлюємо...';
                statusEl.className = 'acc-save-msg acc-save-msg--ok';
                if (cmResendTimer) clearInterval(cmResendTimer);
                setTimeout(function () {
                    closeContactModal();
                    window.location.reload();
                }, 800);
            } else {
                statusEl.textContent = data.error || 'Невірний код';
                statusEl.className = 'acc-save-msg acc-save-msg--err';
            }
        } catch {
            statusEl.textContent = 'Помилка з\'єднання';
            statusEl.className = 'acc-save-msg acc-save-msg--err';
        }
    };

    // ── Відв'язати контакт ───────────────────────────────────────
    window.unlinkContact = async function (type) {
        var labels = { phone: 'телефон', email: 'email', telegram: 'Telegram' };
        var result = await Swal.fire({
            title: 'Відв\'язати ' + (labels[type] || type) + '?',
            icon: 'question',
            showCancelButton: true,
            confirmButtonText: 'Так',
            cancelButtonText: 'Скасувати',
            confirmButtonColor: '#dc2626',
            background: 'var(--sh-bg)',
            color: 'var(--sh-text)'
        });
        if (!result.isConfirmed) return;

        try {
            var resp = await fetch('/Account/UnlinkContact', {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({ type: type })
            });
            var data = await resp.json();
            if (data.success) {
                window.location.reload();
            } else {
                alert(data.error || 'Помилка');
            }
        } catch {
            alert('Помилка з\'єднання');
        }
    };

    window.unlinkTelegram = function () { window.unlinkContact('telegram'); };

    // ── Повторне надсилання ──────────────────────────────────────
    window.cmResend = async function () {
        document.getElementById('cmStep2').style.display = 'none';
        document.getElementById('cmStep1').style.display = 'block';
        document.getElementById('cmStubHint').style.display = 'none';
        var btn = document.getElementById('cmSendBtn');
        btn.disabled = false;
        btn.textContent = 'Надіслати код';
        await window.cmSendCode();
    };

    function startCmResendTimer(sec) {
        var btn = document.getElementById('cmResendBtn');
        var timerEl = document.getElementById('cmResendTimer');
        btn.style.display = 'none';
        if (cmResendTimer) clearInterval(cmResendTimer);
        timerEl.textContent = '(' + sec + 'с)';
        cmResendTimer = setInterval(function () {
            sec--;
            timerEl.textContent = '(' + sec + 'с)';
            if (sec <= 0) {
                clearInterval(cmResendTimer);
                timerEl.textContent = '';
                btn.style.display = 'inline';
            }
        }, 1000);
    }

    window.cmFillStub = function () {
        document.getElementById('cmCode').value = cmStubCode;
        setTimeout(window.cmVerifyCode, 300);
    };

    // Автоверифікація при 6 цифрах
    document.addEventListener('DOMContentLoaded', function () {
        var codeInput = document.getElementById('cmCode');
        if (codeInput) {
            codeInput.addEventListener('input', function () {
                this.value = this.value.replace(/\D/g, '');
                if (this.value.length === 6) window.cmVerifyCode();
            });
        }
    });

    function showStep1Err(msg) {
        var el = document.getElementById('cmStep1Err');
        el.textContent = msg;
        el.style.display = 'block';
    }

})();