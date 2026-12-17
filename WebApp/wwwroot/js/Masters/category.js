(function () {
    'use strict';

    const gridElement = document.getElementById('categoryGrid');
    const searchForm = document.getElementById('categorySearchForm');
    const searchInput = document.getElementById('categorySearch');
    const clearButton = document.getElementById('clearCategorySearch');
    const pageConfig = window.categoryPageConfig || {};
    if (!gridElement || !searchForm || !window.TabulatorHelper) return;

    let rows = [];
    try {
        rows = JSON.parse(document.getElementById('categoryGridData')?.textContent || '[]');
    } catch (error) {
        console.error('Could not read category list data.', error);
    }

    const columns = [
        { title: 'Id', field: 'id', width: 90, hozAlign: 'right', sorter: 'number' },
        { title: 'Category Name', field: 'categoryName', minWidth: 180, widthGrow: 3, headerSort: true },
        {
            title: 'Is Active', field: 'isActive', width: 115, hozAlign: 'center',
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
            cellClick: function (_event, cell) {
                const deleteButton = _event.target.closest('.category-delete-button');
                if (deleteButton) {
                    const row = cell.getRow().getData();
                    if (!window.confirm('Delete category "' + row.categoryName + '"? It can only be deleted when no subcategories or items reference it.')) return;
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
        placeholder: 'No categories found',
        rowFormatter: function (row) {
            if (Number(row.getData().id) === Number(pageConfig.editedId)) {
                row.getElement().classList.add('category-row-selected');
            }
        }
    }).then(function (table) {
        window._categoryTable = table;

        function applySearch() {
            const term = searchInput.value.trim().toLocaleLowerCase();
            if (!term) {
                table.clearFilter(true);
                return;
            }
            table.setFilter(function (data) {
                return String(data.id).includes(term) ||
                    String(data.categoryName || '').toLocaleLowerCase().includes(term) ||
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
        console.error('Could not initialize the category grid.', error);
    });
})();
