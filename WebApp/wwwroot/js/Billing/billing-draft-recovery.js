(function () {
    'use strict';

    var storageKey = 'webapp.fireWorksBilling.draft.v1';
    var fieldIds = [
        'customerType', 'mobile', 'mobile2', 'customerName', 'address', 'customerId',
        'discountPerItem', 'discountPercentage', 'invoiceNo', 'pincode', 'pos', 'stateCode',
        'loc', 'customerGstin', 'vehicleNo', 'ownerName', 'eWayBillNo', 'amountPaid',
        'estimateRadio', 'invoiceRadio'
    ];
    var currentTable;
    var suppressSave = false;

    function clear() {
        try { sessionStorage.removeItem(storageKey); } catch (_error) { }
    }

    function capture(table) {
        if (suppressSave || Number(document.getElementById('billId')?.value || 0) > 0) return;
        try {
            var fields = {};
            fieldIds.forEach(function (id) {
                var element = document.getElementById(id);
                if (element) fields[id] = element.type === 'radio' ? element.checked : element.value;
            });
            var rows = table && typeof table.getData === 'function' ? table.getData() : [];
            if (!rows.length && !fields.customerName && !fields.mobile && !fields.address) {
                clear();
                return;
            }
            sessionStorage.setItem(storageKey, JSON.stringify({ savedAt: Date.now(), fields: fields, rows: rows }));
        } catch (_error) { /* Storage can be unavailable; billing remains usable. */ }
    }

    function restore(table) {
        var draft;
        try { draft = JSON.parse(sessionStorage.getItem(storageKey) || 'null'); } catch (_error) { clear(); return; }
        if (!draft || Date.now() - Number(draft.savedAt || 0) > 24 * 60 * 60 * 1000) {
            clear();
            return;
        }
        suppressSave = true;
        Object.keys(draft.fields || {}).forEach(function (id) {
            var element = document.getElementById(id);
            if (!element) return;
            var value = draft.fields[id];
            if (element.type === 'radio') element.checked = Boolean(value);
            else if (id !== 'customerType' || element.querySelector('option[value="' + CSS.escape(String(value)) + '"]')) element.value = value;
        });
        if (table && Array.isArray(draft.rows)) table.setData(draft.rows);
        var estimate = document.getElementById('estimateRadio');
        if (estimate) estimate.dispatchEvent(new Event('change', { bubbles: true }));
        document.dispatchEvent(new CustomEvent('billing:draft-restored'));
        var notice = document.getElementById('billingDraftNotice');
        if (notice) notice.classList.remove('d-none');
        suppressSave = false;

        // Customer type options load asynchronously. Apply the saved value once they arrive.
        var savedType = draft.fields && draft.fields.customerType;
        if (savedType) {
            var attempts = 0;
            var timer = window.setInterval(function () {
                var select = document.getElementById('customerType');
                if (select && select.querySelector('option[value="' + CSS.escape(String(savedType)) + '"]')) {
                    select.value = savedType;
                    capture(currentTable);
                    window.clearInterval(timer);
                } else if (++attempts >= 30) window.clearInterval(timer);
            }, 250);
        }
    }

    function init(tablePromise, isEditingExistingBill) {
        if (isEditingExistingBill) return;
        Promise.resolve(tablePromise).then(function (table) {
            currentTable = table;
            restore(table);
            fieldIds.forEach(function (id) {
                var element = document.getElementById(id);
                if (!element) return;
                element.addEventListener('input', function () { capture(currentTable); });
                element.addEventListener('change', function () { capture(currentTable); });
            });
            if (table && typeof table.on === 'function') {
                table.on('dataChanged', function () { capture(table); });
                table.on('cellEdited', function () { capture(table); });
            }
        }).catch(function () { /* A failed grid initialization should not block billing. */ });
    }

    window.BillingDraftRecovery = { init: init, clear: clear };
})();
