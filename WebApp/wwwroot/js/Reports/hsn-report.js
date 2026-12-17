(function () {
    'use strict';

    var page = document.querySelector('.hsn-report-page');
    if (!page || !window.TabulatorHelper) return;

    var form = document.getElementById('hsnReportFilters');
    var fromDate = document.getElementById('hsnFromDate');
    var toDate = document.getElementById('hsnToDate');
    var grandTotalEl = document.getElementById('hsnGrandTotal');
    var messageEl = document.getElementById('hsnReportMessage');

    var today = new Date();
    var todayValue = new Date(today.getTime() - today.getTimezoneOffset() * 60000).toISOString().slice(0, 10);
    var table;

    fromDate.value = todayValue;
    toDate.value = todayValue;

    function filters() {
        return {
            fromDate: fromDate.value,
            toDate: toDate.value
        };
    }

    function showMessage(text, isError) {
        messageEl.textContent = text || '';
        messageEl.className = text
            ? 'alert mt-3 mb-0 ' + (isError ? 'alert-danger' : 'alert-success')
            : 'alert d-none mt-3 mb-0';
    }

    function validateDates() {
        if (!form.reportValidity()) return false;
        if (fromDate.value > toDate.value) {
            showMessage('From date must not be after to date.', true);
            return false;
        }
        showMessage('', false);
        return true;
    }

    function formatAmount(value) {
        return new Intl.NumberFormat('en-IN', {
            minimumFractionDigits: 2,
            maximumFractionDigits: 2
        }).format(Number(value) || 0);
    }

    function buildPdfUrl() {
        var params = new URLSearchParams(filters());
        return page.dataset.pdfUrl + '?' + params.toString();
    }

    window.TabulatorHelper.createTabulator('#hsnReportGrid', {
        ajaxURL: page.dataset.url,
        ajaxConfig: 'GET',
        ajaxParams: filters(),
        layout: 'fitColumns',
        groupBy: 'hsnCode',
        groupHeader: function (value) {
            var code = value || '-';
            return 'HSN Code : ' + code;
        },
        placeholder: 'No HSN records found for the selected date range.',
        columns: [
            { title: 'Item Type', field: 'typeName', minWidth: 220 },
            {
                title: 'Quantity',
                field: 'quantity',
                width: 140,
                hozAlign: 'right',
                bottomCalc: 'sum',
                bottomCalcFormatter: function (cell) {
                    return Number(cell.getValue() || 0).toLocaleString('en-IN');
                }
            },
            {
                title: 'Invoice Price',
                field: 'invoicePrice',
                width: 180,
                hozAlign: 'right',
                formatter: function (cell) { return formatAmount(cell.getValue()); },
                bottomCalc: 'sum',
                bottomCalcFormatter: function (cell) {
                    return 'HSN Total: ' + formatAmount(cell.getValue());
                }
            }
        ],
        ajaxResponse: function (_url, _params, response) {
            if (!response) {
                grandTotalEl.textContent = '0.00';
                return [];
            }
            grandTotalEl.textContent = formatAmount(response.totalInvoicePrice);
            return response.data || [];
        }
    }).then(function (grid) {
        table = grid;

        form.addEventListener('submit', function (event) {
            event.preventDefault();
            if (!validateDates()) return;
            grid.setData(page.dataset.url, filters());
        });

        document.getElementById('printHsnReport').addEventListener('click', function () {
            if (!validateDates()) return;
            var url = buildPdfUrl();
            var printWindow = window.open(url, '_blank', 'noopener');
            if (!printWindow) {
                showMessage('Pop-up blocked. Allow pop-ups for this site to print the HSN report.', true);
            }
        });

        document.getElementById('clearHsnReport').addEventListener('click', function () {
            fromDate.value = todayValue;
            toDate.value = todayValue;
            grandTotalEl.textContent = '0.00';
            showMessage('', false);
            if (table) table.setData(page.dataset.url, filters());
        });
    }).catch(function (error) {
        showMessage('Unable to initialize the HSN Report grid.', true);
        console.error('HSN Report grid initialization failed.', error);
    });
})();

