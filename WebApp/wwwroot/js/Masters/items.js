(function () {
    'use strict';

    const config = window.itemManagementPageConfig || {};
    const gridElement = document.getElementById('itemQuantitiesGrid');
    const form = document.getElementById('itemForm');
    if (!config.canManage || !gridElement || !window.TabulatorHelper) return;

    const quantityInput = document.getElementById('itemQuantitiesJson');
    const conversionSelect = document.getElementById('itemConversion');
    const itemTypeSelect = document.getElementById('itemType');
    const categorySelect = document.getElementById('itemCategory');
    const subCategorySelect = document.getElementById('itemSubCategory');
    const companySelect = document.getElementById('itemCompany');
    const companySearch = document.getElementById('itemCompanySearch');
    const wholesaleInput = document.getElementById('itemWholeSale');
    const semiWholesaleInput = document.getElementById('itemSemiWholeSale');
    const retailInput = document.getElementById('itemRetail');
    const conversionStatus = document.getElementById('itemConversionStatus');
    const compactGridMedia = window.matchMedia('(max-width: 575.98px)');

    function gridColumnWidths(isCompact) {
        return isCompact
            ? { itemTypeName: 82, quantity: 55, wholeSale: 68, semiWholeSale: 76, retail: 60 }
            : { itemTypeName: 230, quantity: 120, wholeSale: 130, semiWholeSale: 180, retail: 110 };
    }

    function readInitialRows() {
        try { return JSON.parse(document.getElementById('itemQuantityGridData')?.textContent || '[]'); }
        catch (error) { console.error('Could not read item conversion quantities.', error); return []; }
    }

    function numericValue(element) {
        const value = Number(element?.value);
        return Number.isFinite(value) && value >= 0 ? value : 0;
    }

    function companyMargins() {
        return {
            semi: Number(companySearch?.dataset.semiWholeSaleMargin) || 0,
            retail: Number(companySearch?.dataset.retailMargin) || 0
        };
    }

    function syncRows(table) {
        const rows = table.getData().map(function (row) {
            return {
                itemTypeId: Number(row.itemTypeId) || 0,
                itemTypeName: row.itemTypeName || '',
                quantity: row.quantity === '' || row.quantity === null || row.quantity === undefined ? null : Number(row.quantity),
                wholeSale: Number(row.wholeSale) || 0,
                semiWholeSale: Number(row.semiWholeSale) || 0,
                retail: Number(row.retail) || 0
            };
        });
        quantityInput.value = JSON.stringify(rows);
    }

    function recalculate(table) {
        const basePrices = {
            wholeSale: numericValue(wholesaleInput),
            semiWholeSale: numericValue(semiWholesaleInput),
            retail: numericValue(retailInput)
        };
        let multiplier = 1;
        const rows = table.getData();
        for (let index = rows.length - 1; index >= 0; index--) {
            const quantity = Number(rows[index].quantity);
            const validQuantity = Number.isInteger(quantity) && quantity > 0;
            rows[index].wholeSale = validQuantity ? Math.round(basePrices.wholeSale * multiplier * 100) / 100 : 0;
            rows[index].semiWholeSale = validQuantity ? Math.round(basePrices.semiWholeSale * multiplier * 100) / 100 : 0;
            rows[index].retail = validQuantity ? Math.round(basePrices.retail * multiplier * 100) / 100 : 0;
            if (validQuantity) multiplier *= quantity;
        }
        table.replaceData(rows).then(function () { syncRows(table); });
    }

    function formatPrice(cell) {
        const value = Number(cell.getValue());
        return Number.isFinite(value) ? value.toFixed(2) : '0.00';
    }

    let initialRows = readInitialRows();
    if (!initialRows.length && Number(conversionSelect.value) > 0) {
        // When a conversion is selected on a new item, fetch its ordered item types below.
        initialRows = [];
    }

    const initialGridWidths = gridColumnWidths(compactGridMedia.matches);

    TabulatorHelper.createTabulator(gridElement, {
        data: initialRows,
        layout: 'fitColumns',
        // Keep the editable quantity column in the grid on mobile; collapsed cells are read-only.
        responsiveLayout: false,
        pagination: false,
        editTriggerEvent: 'click',
        headerWordWrap: true,
        placeholder: 'Select a conversion to load its item types',
        columns: [
            { title: 'Item Type', field: 'itemTypeName', width: initialGridWidths.itemTypeName, minWidth: 64, widthGrow: 1, widthShrink: 1, headerSort: false },
            {
                title: 'Quantity', field: 'quantity', width: initialGridWidths.quantity, minWidth: 44, widthGrow: 1, widthShrink: 1, hozAlign: 'right', headerSort: false,
                editor: 'number', editorParams: { min: 1, step: 1 },
                editable: function (cell) { return cell.getRow().getPosition(true) !== 1; },
                formatter: function (cell) { return cell.getValue() === null || cell.getValue() === undefined ? '' : cell.getValue(); }
            },
            { title: 'Wholesale', field: 'wholeSale', width: initialGridWidths.wholeSale, minWidth: 55, widthGrow: 1, widthShrink: 1, hozAlign: 'right', headerSort: false, formatter: formatPrice },
            { title: 'Semi Wholesale', field: 'semiWholeSale', width: initialGridWidths.semiWholeSale, minWidth: 65, widthGrow: 1, widthShrink: 1, hozAlign: 'right', headerSort: false, formatter: formatPrice },
            { title: 'Retail', field: 'retail', width: initialGridWidths.retail, minWidth: 48, widthGrow: 1, widthShrink: 1, hozAlign: 'right', headerSort: false, formatter: formatPrice }
        ]
    }).then(function (table) {
        window._itemQuantitiesTable = table;
        compactGridMedia.addEventListener('change', function (event) {
            const widths = gridColumnWidths(event.matches);
            Object.keys(widths).forEach(function (field) {
                const column = table.getColumn(field);
                if (column) column.setWidth(widths[field]);
            });
            table.redraw(true);
        });
        syncRows(table);

        table.on('cellEdited', function (cell) {
            if (cell.getField() === 'quantity') recalculate(table);
            else syncRows(table);
        });
        table.on('dataChanged', function () { syncRows(table); });

        async function loadConversion(conversionId) {
            if (!conversionId) {
                await table.setData([]);
                conversionStatus.textContent = '';
                syncRows(table);
                return;
            }

            conversionStatus.textContent = 'Loading item types…';
            try {
                const url = new URL(config.conversionTypesUrl, window.location.origin);
                url.searchParams.set('conversionId', conversionId);
                const response = await fetch(url, { headers: { 'Accept': 'application/json' } });
                if (!response.ok) throw new Error('Could not load the selected conversion.');
                const result = await response.json();
                if (!result.success || !Array.isArray(result.data) || result.data.length === 0) {
                    await table.setData([]);
                    conversionStatus.textContent = 'This conversion has no item types.';
                    syncRows(table);
                    return;
                }

                const rows = result.data.map(function (row, index) {
                    return {
                        itemTypeId: row.itemTypeId,
                        itemTypeName: row.itemTypeName,
                        itemOrder: row.itemOrder,
                        quantity: index === 0 ? 1 : null,
                        wholeSale: 0,
                        semiWholeSale: 0,
                        retail: 0
                    };
                });
                await table.setData(rows);
                conversionStatus.textContent = rows.length + ' item type(s)';
                recalculate(table);
            } catch (error) {
                console.error(error);
                conversionStatus.textContent = 'Unable to load conversion item types.';
            }
        }

        conversionSelect.addEventListener('change', function () { loadConversion(conversionSelect.value); });
        [wholesaleInput, semiWholesaleInput, retailInput].forEach(function (input) {
            input.addEventListener('input', function () {
                if (input === wholesaleInput) {
                    const margins = companyMargins();
                    semiWholesaleInput.value = (numericValue(wholesaleInput) * (1 + margins.semi / 100)).toFixed(0);
                    retailInput.value = (numericValue(wholesaleInput) * (1 + margins.retail / 100)).toFixed(0);
                }
                recalculate(table);
            });
        });
        companySelect.addEventListener('change', function () {
            // The WinForms form loads company margins and applies them when wholesale is entered.
            if (wholesaleInput.value !== '') wholesaleInput.dispatchEvent(new Event('input', { bubbles: true }));
        });

        form.addEventListener('submit', function (event) {
            syncRows(table);
            const rows = table.getData();
            const selectedItemType = Number(itemTypeSelect.value) || 0;
            if (rows.length === 0 || rows.some(row => !Number.isInteger(Number(row.quantity)) || Number(row.quantity) <= 0) ||
                Number(rows[0]?.quantity) !== 1) {
                event.preventDefault();
                window.alert('Choose a conversion with item types, enter a positive quantity for every row, and keep the first quantity at 1.');
                return;
            }
            if (selectedItemType <= 0) {
                event.preventDefault();
                window.alert('Select an active item type from the suggestions.');
            }
        });

        if (Number(conversionSelect.value) > 0 && initialRows.length === 0) loadConversion(conversionSelect.value);
        if (initialRows.length > 0) conversionStatus.textContent = initialRows.length + ' item type(s)';
    }).catch(function (error) { console.error('Could not initialize item conversion quantities.', error); });
})();
