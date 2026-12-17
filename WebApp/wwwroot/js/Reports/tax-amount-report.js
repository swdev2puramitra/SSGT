(function () {
    'use strict';

    var page = document.querySelector('.tax-amount-report-page');
    if (!page || !window.TabulatorHelper) return;

    var form = document.getElementById('taxAmountFilters');
    var fromDate = document.getElementById('taxAmountFromDate');
    var toDate = document.getElementById('taxAmountToDate');
    var totalTaxableEl = document.getElementById('taxTotalTaxable');
    var totalCgstEl = document.getElementById('taxTotalCgst');
    var totalSgstEl = document.getElementById('taxTotalSgst');
    var totalIgstEl = document.getElementById('taxTotalIgst');
    var messageEl = document.getElementById('taxAmountMessage');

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

    function formatOptionalAmount(value) {
        var num = Number(value) || 0;
        return num > 0 ? formatAmount(num) : '';
    }

    function formatDate(iso) {
        if (!iso) return '';
        var d = new Date(iso);
        if (Number.isNaN(d.getTime())) return String(iso);
        return d.toLocaleDateString('en-GB', {
            day: '2-digit',
            month: 'short',
            year: 'numeric'
        }).replace(/ /g, '-');
    }

    function resetTotals() {
        totalTaxableEl.textContent = '0.00';
        totalCgstEl.textContent = '0.00';
        totalSgstEl.textContent = '0.00';
        totalIgstEl.textContent = '0.00';
    }

    function buildPdfUrl() {
        var params = new URLSearchParams(filters());
        return page.dataset.pdfUrl + '?' + params.toString();
    }

    window.TabulatorHelper.createTabulator('#taxAmountGrid', {
        ajaxURL: page.dataset.url,
        ajaxConfig: 'GET',
        ajaxParams: filters(),
        layout: 'fitColumns',
        groupBy: 'billNo',
        groupHeader: function (value, _count, data) {
            var first = (data && data.length > 0) ? data[0] : {};
            var billDate = formatDate(first.createdDate);
            var name = first.name || '';
            var gstin = first.custGstin || '';
            return 'Bill No. : ' + (value || '') +
                '   |   Bill Date : ' + billDate +
                '   |   Name : ' + name +
                (gstin ? '   |   GST No. : ' + gstin : '');
        },
        placeholder: 'No tax records found for the selected date range.',
        columns: [
            {
                title: 'Tax Rate',
                field: 'gst',
                width: 110,
                hozAlign: 'right',
                formatter: function (cell) { return formatOptionalAmount(cell.getValue()); }
            },
            {
                title: 'Taxable Amount',
                field: 'taxableAmount',
                minWidth: 140,
                hozAlign: 'right',
                formatter: function (cell) { return formatAmount(cell.getValue()); },
                bottomCalc: 'sum',
                bottomCalcFormatter: function (cell) { return formatAmount(cell.getValue()); }
            },
            {
                title: 'CGST',
                field: 'cgst',
                minWidth: 120,
                hozAlign: 'right',
                formatter: function (cell) { return formatOptionalAmount(cell.getValue()); },
                bottomCalc: 'sum',
                bottomCalcFormatter: function (cell) { return formatAmount(cell.getValue()); }
            },
            {
                title: 'SGST',
                field: 'sgst',
                minWidth: 120,
                hozAlign: 'right',
                formatter: function (cell) { return formatOptionalAmount(cell.getValue()); },
                bottomCalc: 'sum',
                bottomCalcFormatter: function (cell) { return formatAmount(cell.getValue()); }
            },
            {
                title: 'IGST',
                field: 'igst',
                minWidth: 120,
                hozAlign: 'right',
                formatter: function (cell) { return formatOptionalAmount(cell.getValue()); },
                bottomCalc: 'sum',
                bottomCalcFormatter: function (cell) { return formatAmount(cell.getValue()); }
            },
            {
                title: 'Total',
                field: 'total',
                minWidth: 130,
                hozAlign: 'right',
                formatter: function (cell) { return formatOptionalAmount(cell.getValue()); },
                bottomCalc: 'sum',
                bottomCalcFormatter: function (cell) { return formatAmount(cell.getValue()); }
            }
        ],
        ajaxResponse: function (_url, _params, response) {
            if (!response) {
                resetTotals();
                return [];
            }
            totalTaxableEl.textContent = formatAmount(response.totalTaxableAmount);
            totalCgstEl.textContent = formatAmount(response.totalCgst);
            totalSgstEl.textContent = formatAmount(response.totalSgst);
            totalIgstEl.textContent = formatAmount(response.totalIgst);
            return response.data || [];
        }
    }).then(function (grid) {
        table = grid;

        form.addEventListener('submit', function (event) {
            event.preventDefault();
            if (!validateDates()) return;
            grid.setData(page.dataset.url, filters());
        });

        document.getElementById('printTaxAmountReport').addEventListener('click', function () {
            if (!validateDates()) return;
            var printWindow = window.open(buildPdfUrl(), '_blank', 'noopener');
            if (!printWindow) {
                showMessage('Pop-up blocked. Allow pop-ups for this site to print the Tax Amount report.', true);
            }
        });

        document.getElementById('clearTaxAmountReport').addEventListener('click', function () {
            fromDate.value = todayValue;
            toDate.value = todayValue;
            resetTotals();
            showMessage('', false);
            if (table) table.setData(page.dataset.url, filters());
        });
    }).catch(function (error) {
        showMessage('Unable to initialize the Tax Amount Report grid.', true);
        console.error('Tax Amount Report grid initialization failed.', error);
    });
})();

