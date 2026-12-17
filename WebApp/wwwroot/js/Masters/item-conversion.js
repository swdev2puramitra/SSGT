(function () {
    'use strict';

    const config = window.itemConversionPageConfig || {};
    const itemTypeOptions = config.itemTypes || [];
    const itemTypeNames = new Map(itemTypeOptions.map(item => [String(item.value), item.label]));
    const searchForm = document.getElementById('conversionSearchForm');
    const searchInput = document.getElementById('conversionSearch');
    const clearSearch = document.getElementById('clearConversionSearch');
    const rowsElement = document.getElementById('conversionGrid');
    const itemRowsElement = document.getElementById('conversionItemsGrid');

    function readJson(id) {
        try { return JSON.parse(document.getElementById(id)?.textContent || '[]'); }
        catch (error) { console.error('Could not read conversion page data.', error); return []; }
    }

    function applyFilter(table) {
        const term = (searchInput.value || '').trim().toLocaleLowerCase();
        if (!term) {
            table.clearFilter(true);
            return;
        }
        table.setFilter(function (data) {
            return String(data.id).includes(term) ||
                String(data.conversionName || '').toLocaleLowerCase().includes(term) ||
                (data.isActive ? 'yes' : 'no').includes(term);
        });
    }

    if (rowsElement && window.TabulatorHelper) {
        TabulatorHelper.createTabulator(rowsElement, {
            data: readJson('conversionGridData'),
            layout: 'fitColumns',
            responsiveLayout: 'hide',
            pagination: 'local',
            paginationSize: 15,
            paginationSizeSelector: [15, 30, 50],
            placeholder: 'No conversions found',
            columns: [
                { title: 'Id', field: 'id', width: 95, hozAlign: 'right', sorter: 'number' },
                { title: 'Conversion Name', field: 'conversionName', minWidth: 100, widthGrow: 3 },
                {
                    title: 'Is Active', field: 'isActive', width: 100, hozAlign: 'center',
                    formatter: function (cell) {
                        const active = cell.getValue() === true;
                        return '<span class="category-status ' + (active ? 'is-active' : 'is-inactive') + '">' + (active ? 'Yes' : 'No') + '</span>';
                    }
                }
            ].concat(config.canManage ? [{
                title: 'Action', field: 'id', width: 100, hozAlign: 'center', headerSort: false,
                formatter: function () { return '<button type="button" class="btn btn-sm btn-outline-primary">Edit</button>'; },
                cellClick: function (event, cell) {
                    const url = new URL(config.editUrl, window.location.origin);
                    url.searchParams.set('editId', cell.getValue());
                    if (searchInput.value.trim()) url.searchParams.set('search', searchInput.value.trim());
                    window.location.assign(url.toString());
                }
            }] : [])
        }).then(function (table) {
            window._itemConversionTable = table;
            searchForm?.addEventListener('submit', function (event) { event.preventDefault(); applyFilter(table); });
            searchInput?.addEventListener('input', function () { applyFilter(table); });
            clearSearch?.addEventListener('click', function () { searchInput.value = ''; applyFilter(table); searchInput.focus(); });
            if (searchInput) applyFilter(table);
        }).catch(function (error) { console.error('Could not initialize conversion list.', error); });
    }

    if (!config.canManage || !itemRowsElement || !window.TabulatorHelper) return;

    const form = document.getElementById('itemConversionForm');
    const jsonInput = document.getElementById('conversionItemsJson');
    let itemRows = readJson('conversionItemsData');
    if (!itemRows.length) itemRows = [{ slNo: 1, itemTypeId: '', itemOrder: 1 }];

    function syncRows(table) {
        const data = table.getData().map(function (item, index) {
            return { slNo: index + 1, itemTypeId: Number(item.itemTypeId) || 0, itemOrder: Number(item.itemOrder) || 0 };
        });
        jsonInput.value = JSON.stringify(data);
    }

    TabulatorHelper.createTabulator(itemRowsElement, {
        data: itemRows,
        layout: 'fitColumns',
        // Keep editable cells in the grid; hidden responsive columns cannot be edited from the detail panel.
        responsiveLayout: false,
        pagination: false,
        editTriggerEvent: 'click',
        placeholder: 'Add at least one item type',
        columns: [
            { title: '#', field: 'slNo', width: 38, minWidth: 38, hozAlign: 'right', headerSort: false, formatter: function (cell) { return cell.getRow().getPosition(true); } },
            {
                title: 'Item Type', field: 'itemTypeId', width: 150, minWidth: 120, widthGrow: 2,
                editor: function (cell, onRendered, success, cancel) {
                    const input = document.createElement('input');
                    input.type = 'text';
                    input.className = 'form-control form-control-sm';
                    input.autocomplete = 'off';
                    input.value = itemTypeNames.get(String(cell.getValue())) || '';
                    jQuery(input).autocomplete({
                        minLength: 0,
                        source: function (request, respond) {
                            jQuery.getJSON(config.itemTypesUrl, { term: request.term }).done(function (result) {
                                const options = result && result.success ? (result.data || []) : [];
                                respond(options.map(function (option) {
                                    return { label: option.label || option.Label, value: option.value || option.Value, id: option.id || option.Id };
                                }));
                            }).fail(function () { respond([]); });
                        },
                        select: function (_event, ui) {
                            const id = String(ui.item.id);
                            itemTypeNames.set(id, ui.item.value);
                            input.value = ui.item.value;
                            success(Number(id));
                            return false;
                        }
                    });
                    input.addEventListener('blur', function () {
                        const match = Array.from(itemTypeNames.entries()).find(function (entry) { return entry[1] === input.value; });
                        if (match) success(Number(match[0]));
                        else input.value = itemTypeNames.get(String(cell.getValue())) || '';
                    });
                    input.addEventListener('keydown', function (event) { if (event.key === 'Escape') cancel(); });
                    onRendered(function () { input.focus(); input.select(); });
                    return input;
                },
                formatter: function (cell) { return itemTypeNames.get(String(cell.getValue())) || 'Select item type'; }
            },
            { title: 'Item Order', field: 'itemOrder', width: 120, minWidth: 120, hozAlign: 'right', editor: 'number', editorParams: { min: 1, step: 1 } },
            {
                title: '', width: 48, minWidth: 48, hozAlign: 'center', headerSort: false,
                formatter: function () { return '<button type="button" class="btn btn-sm btn-outline-danger" aria-label="Remove item type" title="Remove"><i class="fa-solid fa-trash"></i></button>'; },
                cellClick: function (event, cell) { if (event.target.closest('button')) cell.getRow().delete(); }
            }
        ]
    }).then(function (table) {
        window._itemConversionItemsTable = table;
        table.on('dataChanged', function () { syncRows(table); });
        table.on('cellEdited', function () { syncRows(table); });
        document.getElementById('addConversionItem')?.addEventListener('click', function () {
            table.addRow({ slNo: table.getDataCount() + 1, itemTypeId: '', itemOrder: table.getDataCount() + 1 });
        });
        form?.addEventListener('submit', function (event) {
            syncRows(table);
            const data = table.getData();
            const selectedIds = data.map(row => Number(row.itemTypeId) || 0);
            const orders = data.map(row => Number(row.itemOrder) || 0);
            if (data.length === 0 || selectedIds.some(id => !id) || orders.some(order => order <= 0) ||
                new Set(selectedIds).size !== selectedIds.length || new Set(orders).size !== orders.length) {
                event.preventDefault();
                window.alert('Add at least one row. Select a unique item type and enter a unique item order greater than zero for each row.');
            }
        });
        syncRows(table);
    }).catch(function (error) { console.error('Could not initialize conversion item rows.', error); });
})();
