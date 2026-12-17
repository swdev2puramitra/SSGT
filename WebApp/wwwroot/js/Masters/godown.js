(function () {
    'use strict';

    const gridElement = document.getElementById('godownGrid');
    const searchForm = document.getElementById('godownSearchForm');
    const searchInput = document.getElementById('godownSearch');
    const clearButton = document.getElementById('clearGodownSearch');
    const pageConfig = window.godownPageConfig || {};
    if (!gridElement || !searchForm || !window.TabulatorHelper) return;

    let rows = [];
    try {
        rows = JSON.parse(document.getElementById('godownGridData')?.textContent || '[]');
    } catch (error) {
        console.error('Could not read godown list data.', error);
    }

    const columns = [
        { title: 'Id', field: 'id', width: 80, hozAlign: 'right', sorter: 'number' },
        { title: 'Godown Name', field: 'godownDescription', minWidth: 140, widthGrow: 2 },
        { title: 'Address', field: 'address', minWidth: 180, widthGrow: 3, formatter: 'textarea' },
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
        placeholder: 'No godowns found',
        rowFormatter: function (row) {
            if (Number(row.getData().id) === Number(pageConfig.editedId)) row.getElement().classList.add('category-row-selected');
        }
    }).then(function (table) {
        window._godownTable = table;
        function applySearch() {
            const term = searchInput.value.trim().toLocaleLowerCase();
            if (!term) return table.clearFilter(true);
            table.setFilter(function (data) {
                return String(data.id).includes(term) ||
                    String(data.godownDescription || '').toLocaleLowerCase().includes(term) ||
                    String(data.address || '').toLocaleLowerCase().includes(term) ||
                    (data.isActive ? 'yes' : 'no').includes(term);
            });
        }
        searchForm.addEventListener('submit', function (event) { event.preventDefault(); applySearch(); });
        searchInput.addEventListener('input', applySearch);
        clearButton.addEventListener('click', function () { searchInput.value = ''; applySearch(); searchInput.focus(); });
        applySearch();
    }).catch(function (error) { console.error('Could not initialize the godown grid.', error); });
})();
