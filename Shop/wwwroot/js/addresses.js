// Додай в @section Scripts в Account/Index.cshtml
// (всередині існуючого IIFE, перед switchTab('@activeTab'))

// ── Адреси ────────────────────────────────────────────────────────
var addressesCache = [];
var addressesLoaded = false;

window.loadAddresses = async function () {
    if (addressesLoaded) return;
    try {
        var r = await fetch('/Account/GetAddresses');
        addressesCache = await r.json();
        renderAddresses(addressesCache);
        addressesLoaded = true;
    } catch { }
};

function renderAddresses(list) {
    var container = document.getElementById('addressesList');
    if (!list.length) {
        container.innerHTML = '<div class="acc-empty"><i class="bi bi-geo-alt"></i><span>Адрес поки немає</span></div>';
        return;
    }
    container.innerHTML = list.map(function (a) {
        return '<div class="acc-contact-item">'
            + '<div class="acc-contact-icon"><i class="bi bi-geo-alt"></i></div>'
            + '<div class="acc-contact-info">'
            + '<div class="acc-contact-value">' + a.city + ', ' + a.street + ', ' + a.building + '</div>'
            + (a.isDefault ? '<div style="margin-top:3px"><span class="acc-badge acc-badge--ok"><i class="bi bi-star-fill"></i> Основна</span></div>' : '')
            + '</div>'
            + '<div class="acc-contact-actions">'
            + (!a.isDefault ? '<button class="acc-btn-link" onclick="setDefaultAddress(' + a.addressID + ')">Основна</button>' : '')
            + '<button class="acc-btn-link" onclick="openAddressModal(' + a.addressID + ')"><i class="bi bi-pencil"></i></button>'
            + '<button class="acc-btn-link acc-btn-link--danger" onclick="deleteAddress(' + a.addressID + ')"><i class="bi bi-trash3"></i></button>'
            + '</div>'
            + '</div>';
    }).join('');
}

window.openAddressModal = function (addressId) {
    document.getElementById('addressModalTitle').textContent = addressId ? 'Редагувати адресу' : 'Нова адреса';
    document.getElementById('amAddressId').value = addressId || '';
    document.getElementById('amCity').value = '';
    document.getElementById('amStreet').value = '';
    document.getElementById('amBuilding').value = '';
    document.getElementById('addressMsg').textContent = '';

    if (addressId) {
        var a = addressesCache.find(function (x) { return x.addressID === addressId; });
        if (a) {
            document.getElementById('amCity').value = a.city;
            document.getElementById('amStreet').value = a.street;
            document.getElementById('amBuilding').value = a.building;
        }
    }

    document.getElementById('addressModalOverlay').style.display = 'flex';
    document.body.style.overflow = 'hidden';
    setTimeout(function () { document.getElementById('amCity').focus(); }, 100);
};

window.closeAddressModal = function (e) {
    if (e && e.target !== document.getElementById('addressModalOverlay')) return;
    document.getElementById('addressModalOverlay').style.display = 'none';
    document.body.style.overflow = '';
};

window.saveAddress = async function () {
    var msg = document.getElementById('addressMsg');
    msg.textContent = ''; msg.className = 'acc-save-msg';
    var addressId = document.getElementById('amAddressId').value;
    var city = document.getElementById('amCity').value.trim();
    var street = document.getElementById('amStreet').value.trim();
    var building = document.getElementById('amBuilding').value.trim();

    if (!city || !street || !building) {
        msg.textContent = 'Заповніть всі поля';
        msg.className = 'acc-save-msg acc-save-msg--err';
        return;
    }

    try {
        var resp = await fetch('/Account/SaveAddress', {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({
                addressID: addressId ? +addressId : null,
                city, street, building
            })
        });
        var data = await resp.json();
        if (data.success) {
            closeAddressModal();
            addressesLoaded = false;
            loadAddresses();
        } else {
            msg.textContent = data.error || 'Помилка';
            msg.className = 'acc-save-msg acc-save-msg--err';
        }
    } catch {
        msg.textContent = 'Помилка з\'єднання';
        msg.className = 'acc-save-msg acc-save-msg--err';
    }
};

window.deleteAddress = async function (addressId) {
    var result = await Swal.fire({
        title: 'Видалити адресу?',
        icon: 'warning',
        showCancelButton: true,
        confirmButtonText: 'Так, видалити',
        cancelButtonText: 'Скасувати',
        confirmButtonColor: '#dc2626',
        background: 'var(--sh-bg)',
        color: 'var(--sh-text)'
    });
    if (!result.isConfirmed) return;
    await fetch('/Account/DeleteAddress', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ addressID: addressId })
    });
    addressesLoaded = false;
    loadAddresses();
};

window.setDefaultAddress = async function (addressId) {
    await fetch('/Account/SetDefaultAddress', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ addressID: addressId })
    });
    addressesLoaded = false;
    loadAddresses();
};