(function () {
    'use strict';

    const grid = document.getElementById('itemStockOrderGrid');
    const form = document.getElementById('itemStockOrderFilterForm');
    const input = document.getElementById('itemStockOrderItemFilter');
    const clearButton = document.getElementById('clearItemStockOrderFilter');
    const count = document.getElementById('itemStockOrderFilterCount');
    if (!grid || !form || !window.TabulatorHelper) return;

    const rows = Array.isArray(window.itemStockOrderReportData) ? window.itemStockOrderReportData : [];
    const columns = [
        { title: 'SL', field: 'slNo', width: 60, hozAlign: 'center' },
        { title: 'Item Code', field: 'itemCode', width: 120 },
        { title: 'Item Name', field: 'itemName', minWidth: 220 },
        { title: 'Stock Available', field: 'availableQuantity', width: 150, hozAlign: 'right' },
        { title: 'Available Details', field: 'availableDetails', minWidth: 190 },
        { title: 'Ordered', field: 'orderedQuantity', width: 120, hozAlign: 'right' },
        { title: 'Ordered Details', field: 'orderedDetails', minWidth: 190 },
        {
            title: 'Required', field: 'requiredQuantity', width: 120, hozAlign: 'right',
            formatter: function (cell) {
                const value = Number(cell.getValue() || 0);
                return value > 0
                    ? '<span class="text-danger fw-bold">' + value + '</span>'
                    : '<span class="text-success fw-bold">0</span>';
            }
        },
        { title: 'Required Details', field: 'requiredDetails', minWidth: 190 }
    ];

    window.TabulatorHelper.createTabulator(grid, {
        data: rows,
        columns: columns,
        pagination: 'local',
        paginationSize: 15,
        paginationSizeSelector: [15, 30, 50],
        placeholder: 'No records found',
        layout: 'fitColumns',
        layoutColumnsOnNewData: true
    }).then(function (table) {
        window._itemStockOrderTable = table;

        function applyFilter() {
            const term = input.value.trim().toLocaleLowerCase();
            if (!term) {
                table.clearFilter(true);
            } else {
                table.setFilter(function (row) {
                    return String(row.itemId).includes(term) ||
                        String(row.itemCode || '').toLocaleLowerCase().includes(term) ||
                        String(row.itemName || '').toLocaleLowerCase().includes(term);
                });
            }
            if (count) {
                const visible = table.getDataCount('active');
                count.textContent = 'Showing ' + visible + ' of ' + rows.length + ' items';
            }
        }

        form.addEventListener('submit', function (event) {
            event.preventDefault();
            applyFilter();
        });
        input.addEventListener('input', applyFilter);
        clearButton.addEventListener('click', function () {
            input.value = '';
            applyFilter();
            input.focus();
        });
        applyFilter();
    }).catch(function (error) {
        console.error('Failed to initialize item stock/order report grid.', error);
    });
})();
