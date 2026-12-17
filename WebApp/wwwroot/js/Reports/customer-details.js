(function () {
    'use strict';

    var page = document.querySelector('.customer-details-page');
    if (!page || !window.TabulatorHelper) return;

    var form = document.getElementById('customerDetailsFilters');
    var nameInput = document.getElementById('customerFilterName');
    var mobileInput = document.getElementById('customerFilterMobile');
    var typeSelect = document.getElementById('customerFilterType');
    var messageEl = document.getElementById('customerDetailsMessage');
    var table;
    var debounceTimer;

    function filters() {
        return {
            name: (nameInput.value || '').trim(),
            mobile: (mobileInput.value || '').trim(),
            customerType: typeSelect.value || ''
        };
    }

    function showMessage(text, isError) {
        messageEl.textContent = text || '';
        messageEl.className = text
            ? 'alert mt-3 mb-0 ' + (isError ? 'alert-danger' : 'alert-success')
            : 'alert d-none mt-3 mb-0';
    }

    function reloadGrid() {
        if (table) {
            table.setData(page.dataset.url, filters());
        }
    }

    window.TabulatorHelper.createTabulator('#customerDetailsGrid', {
        ajaxURL: page.dataset.url,
        ajaxConfig: 'GET',
        ajaxParams: filters(),
        layout: 'fitColumns',
        pagination: true,
        paginationMode: 'local',
        paginationSize: 20,
        paginationSizeSelector: [20, 50, 100],
        placeholder: 'No customers found for these filters.',
        columns: [
            { title: 'Sl. No.', field: 'slNo', width: 85, hozAlign: 'center', headerSort: false },
            { title: 'Name', field: 'customerName', minWidth: 200 },
            { title: 'Address', field: 'address', minWidth: 220, formatter: 'textarea' },
            { title: 'Mobile', field: 'mobile', width: 140 },
            { title: 'Customer Type', field: 'customerType', width: 160 }
        ]
    }).then(function (grid) {
        table = grid;

        form.addEventListener('submit', function (event) {
            event.preventDefault();
            showMessage('', false);
            reloadGrid();
        });

        nameInput.addEventListener('input', function () {
            clearTimeout(debounceTimer);
            debounceTimer = setTimeout(reloadGrid, 250);
        });

        mobileInput.addEventListener('input', function () {
            clearTimeout(debounceTimer);
            debounceTimer = setTimeout(reloadGrid, 250);
        });

        typeSelect.addEventListener('change', reloadGrid);

        document.getElementById('clearCustomerDetails').addEventListener('click', function () {
            nameInput.value = '';
            mobileInput.value = '';
            typeSelect.value = '';
            showMessage('', false);
            reloadGrid();
        });
    }).catch(function (error) {
        showMessage('Unable to initialize the Customer Details grid.', true);
        console.error('Customer Details grid initialization failed.', error);
    });
})();

