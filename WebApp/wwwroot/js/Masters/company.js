(function () {
    'use strict';

    const gridElement = document.getElementById('companyGrid');
    const searchForm = document.getElementById('companySearchForm');
    const searchInput = document.getElementById('companySearch');
    const clearButton = document.getElementById('clearCompanySearch');
    const pageConfig = window.companyPageConfig || {};
    if (!gridElement || !searchForm || !window.TabulatorHelper) return;

    let rows = [];
    try {
        rows = JSON.parse(document.getElementById('companyGridData')?.textContent || '[]');
    } catch (error) {
        console.error('Could not read company list data.', error);
    }

    const columns = [
        { title: 'Id', field: 'id', width: 80, hozAlign: 'right', sorter: 'number' },
        { title: 'Company Name', field: 'companyName', minWidth: 160, widthGrow: 3 },
        { title: 'Semi-Wholesale (%)', field: 'semiWholeSale', minWidth: 140, hozAlign: 'right', formatter: function (cell) { return Number(cell.getValue()).toFixed(2); } },
        { title: 'Retail (%)', field: 'retail', minWidth: 105, hozAlign: 'right', formatter: function (cell) { return Number(cell.getValue()).toFixed(2); } },
        {
            title: 'Is Active', field: 'isActive', width: 105, hozAlign: 'center',
            formatter: function (cell) {
                const active = cell.getValue() === true;
                return '<span class="category-status ' + (active ? 'is-active' : 'is-inactive') + '">' + (active ? 'Yes' : 'No') + '</span>';
            }
        }
    ];

    if (pageConfig.canManage) {
        columns.push({
            title: 'Action', field: 'id', width: 90, hozAlign: 'center', headerSort: false,
            formatter: function () { return '<button type="button" class="btn btn-sm btn-outline-primary category-edit-button">Edit</button>'; },
            cellClick: function (event, cell) {
                if (!event.target.closest('.category-edit-button')) return;
                const url = new URL(pageConfig.editUrl, window.location.origin);
                url.searchParams.set('editId', cell.getValue());
                if (searchInput.value.trim()) url.searchParams.set('search', searchInput.value.trim());
                window.location.assign(url.toString());
            }
        });
    }

    TabulatorHelper.createTabulator(gridElement, {
        data: rows,
        columns: columns,
        layout: 'fitColumns',
        responsiveLayout: false,
        pagination: 'local',
        paginationSize: 15,
        paginationSizeSelector: [15, 30, 50],
        placeholder: 'No companies found',
        rowFormatter: function (row) {
            if (Number(row.getData().id) === Number(pageConfig.editedId)) row.getElement().classList.add('category-row-selected');
        }
    }).then(function (table) {
        window._companyTable = table;
        function applySearch() {
            const term = searchInput.value.trim().toLocaleLowerCase();
            if (!term) return table.clearFilter(true);
            table.setFilter(function (data) {
                return String(data.id).includes(term) ||
                    String(data.companyName || '').toLocaleLowerCase().includes(term) ||
                    String(data.semiWholeSale).includes(term) ||
                    String(data.retail).includes(term) ||
                    (data.isActive ? 'yes' : 'no').includes(term);
            });
        }
        searchForm.addEventListener('submit', function (event) { event.preventDefault(); applySearch(); });
        searchInput.addEventListener('input', applySearch);
        clearButton.addEventListener('click', function () { searchInput.value = ''; applySearch(); searchInput.focus(); });
        applySearch();
    }).catch(function (error) { console.error('Could not initialize the company grid.', error); });
})();
