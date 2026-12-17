(function () {
    'use strict';

    var page = document.querySelector('.stock-trend-page');
    if (!page || !window.TabulatorHelper) return;

    var form = document.getElementById('stockTrendFilters');
    var fromDate = document.getElementById('stockTrendFromDate');
    var toDate = document.getElementById('stockTrendToDate');
    var customerType = document.getElementById('stockTrendCustomerType');
    var total = document.getElementById('stockTrendTotal');
    var message = document.getElementById('stockTrendMessage');
    var today = new Date();
    var todayValue = new Date(today.getTime() - today.getTimezoneOffset() * 60000).toISOString().slice(0, 10);
    var table;

    function filters() {
        return {
            fromDate: fromDate.value,
            toDate: toDate.value,
            customerType: customerType.value || ''
        };
    }

    function showMessage(text, isError) {
        message.textContent = text || '';
        message.className = text ? 'alert mt-3 mb-0 ' + (isError ? 'alert-danger' : 'alert-success') : 'alert d-none mt-3 mb-0';
    }

    function formatAmount(value) {
        return new Intl.NumberFormat('en-IN', { minimumFractionDigits: 2, maximumFractionDigits: 2 }).format(Number(value) || 0);
    }

    fromDate.value = todayValue;
    toDate.value = todayValue;

    window.TabulatorHelper.createTabulator('#stockTrendGrid', {
        ajaxURL: page.dataset.url,
        ajaxConfig: 'GET',
        ajaxParams: filters(),
        pagination: true,
        paginationMode: 'remote',
        paginationSize: 20,
        paginationSizeSelector: [20, 50, 100],
        dataSendParams: { page: 'page', size: 'pageSize' },
        paginationDataReceived: { data: 'data', last_page: 'totalPages', current_page: 'page' },
        layout: 'fitColumns',
        placeholder: 'No bills found for these filters.',
        columns: [
            { title: 'Sl. No.', field: 'slNo', width: 75, hozAlign: 'center', headerSort: false },
            { title: 'Bill No', field: 'billNo', width: 125 },
            { title: 'Name', field: 'customerName', minWidth: 220, variableHeight: true, formatter: 'textarea' },
            {
                title: 'Bill Date', field: 'billDate', width: 150,
                formatter: function (cell) {
                    var value = cell.getValue();
                    if (!value) return '';
                    var date = new Date(value);
                    return Number.isNaN(date.getTime()) ? String(value) : date.toLocaleDateString('en-GB', { day: '2-digit', month: 'short', year: 'numeric' });
                }
            },
            {
                title: 'Bill Amount', field: 'totalBillAmount', width: 155, hozAlign: 'right',
                formatter: function (cell) { return formatAmount(cell.getValue()); }
            }
        ],
        ajaxResponse: function (_url, _params, response) {
            total.textContent = formatAmount(response && response.totalBillAmount);
            return response || { data: [], page: 1, totalPages: 1, total: 0 };
        }
    }).then(function (grid) {
        table = grid;
        form.addEventListener('submit', function (event) {
            event.preventDefault();
            if (!form.reportValidity()) return;
            if (fromDate.value > toDate.value) {
                showMessage('From date must not be after to date.', true);
                return;
            }
            showMessage('', false);
            grid.setPage(1).then(function () { grid.setData(page.dataset.url, filters()); });
        });

        document.getElementById('clearStockTrend').addEventListener('click', function () {
            fromDate.value = todayValue;
            toDate.value = todayValue;
            customerType.value = '';
            total.textContent = '0.00';
            showMessage('', false);
            if (table) table.setData(page.dataset.url, filters());
        });
    }).catch(function (error) {
        showMessage('Unable to initialize the Stock Trend grid.', true);
        console.error('Stock Trend grid initialization failed.', error);
    });
})();
