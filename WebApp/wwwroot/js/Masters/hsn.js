(function () {
    'use strict';

    const gridElement = document.getElementById('hsnGrid');
    const searchForm = document.getElementById('hsnSearchForm');
    const searchInput = document.getElementById('hsnSearch');
    const clearButton = document.getElementById('clearHsnSearch');
    const pageConfig = window.hsnPageConfig || {};
    if (!gridElement || !searchForm || !window.TabulatorHelper) return;

    let rows = [];
    try {
        rows = JSON.parse(document.getElementById('hsnGridData')?.textContent || '[]');
    } catch (error) {
        console.error('Could not read HSN list data.', error);
    }

    function rateColumn(title, field) {
        return {
            title: title,
            field: field,
            width: 95,
            hozAlign: 'right',
            sorter: 'number',
            formatter: function (cell) {
                return Number(cell.getValue() || 0).toFixed(2) + '%';
            }
        };
    }

    const columns = [
        { title: 'HSN Id', field: 'id', width: 90, hozAlign: 'right', sorter: 'number' },
        { title: 'HSN Code', field: 'hsnCode', minWidth: 130, widthGrow: 2 },
        rateColumn('CGST', 'cgst'),
        rateColumn('SGST', 'sgst'),
        rateColumn('IGST', 'igst'),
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
            title: 'Action', field: 'id', width: 155, hozAlign: 'center', headerSort: false,
            formatter: function () {
                return '<div class="category-row-actions">' +
                    '<button type="button" class="btn btn-sm btn-outline-primary category-edit-button">Edit</button>' +
                    '<button type="button" class="btn btn-sm btn-outline-danger category-delete-button">Delete</button>' +
                    '</div>';
            },
            cellClick: function (event, cell) {
                const row = cell.getRow().getData();
                if (event.target.closest('.category-delete-button')) {
                    if (!window.confirm('Delete HSN code "' + row.hsnCode + '"? It can only be deleted when no inventory items reference it.')) return;
                    const token = document.querySelector('input[name="__RequestVerificationToken"]')?.value;
                    const form = document.createElement('form');
                    form.method = 'post';
                    form.action = pageConfig.deleteUrl;
                    [["id", cell.getValue()], ["search", searchInput.value.trim()], ["__RequestVerificationToken", token || ""]]
                        .forEach(function (entry) {
                            const input = document.createElement('input');
                            input.type = 'hidden';
                            input.name = entry[0];
                            input.value = entry[1];
                            form.appendChild(input);
                        });
                    document.body.appendChild(form);
                    form.submit();
                    return;
                }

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
        placeholder: 'No HSN codes found',
        rowFormatter: function (row) {
            if (Number(row.getData().id) === Number(pageConfig.editedId)) {
                row.getElement().classList.add('category-row-selected');
            }
        }
    }).then(function (table) {
        window._hsnTable = table;

        function applySearch() {
            const term = searchInput.value.trim().toLocaleLowerCase();
            if (!term) {
                table.clearFilter(true);
                return;
            }
            table.setFilter(function (data) {
                return String(data.id).includes(term) ||
                    String(data.hsnCode || '').toLocaleLowerCase().includes(term) ||
                    String(data.cgst).includes(term) ||
                    String(data.sgst).includes(term) ||
                    String(data.igst).includes(term) ||
                    (data.isActive ? 'yes' : 'no').includes(term);
            });
        }

        searchForm.addEventListener('submit', function (event) {
            event.preventDefault();
            applySearch();
        });
        searchInput.addEventListener('input', applySearch);
        clearButton.addEventListener('click', function () {
            searchInput.value = '';
            applySearch();
            searchInput.focus();
        });
        applySearch();
    }).catch(function (error) {
        console.error('Could not initialize the HSN grid.', error);
    });
})();
