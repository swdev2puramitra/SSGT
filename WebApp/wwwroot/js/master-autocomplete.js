(function () {
    'use strict';

    function initialize(input) {
        var target = document.getElementById(input.dataset.targetId || '');
        var url = input.dataset.autocompleteUrl;
        if (!target || !url || !window.jQuery || !jQuery.fn.autocomplete) return;
        var parent = input.dataset.dependsOn ? document.getElementById(input.dataset.dependsOn) : null;
        var itemIdSource = input.dataset.itemIdSource ? document.getElementById(input.dataset.itemIdSource) : null;
        var instance = jQuery(input).autocomplete({
            minLength: Number(input.dataset.minLength || 0),
            delay: 180,
            source: function (request, respond) {
                if (parent && !parent.value) return respond([]);
                var data = { term: request.term };
                if (parent && parent.value) data[input.dataset.parentParam || 'categoryId'] = parent.value;
                if (itemIdSource && itemIdSource.value) data[input.dataset.itemIdParam || 'itemId'] = itemIdSource.value;
                jQuery.getJSON(url, data).done(function (result) {
                    var rows = Array.isArray(result) ? result : (result && result.success ? result.data : []);
                    respond((rows || []).map(function (row) {
                        return Object.assign({}, row, {
                            label: row.label || row.Label || row.value || row.Value || '',
                            value: row.value || row.Value || row.label || row.Label || '',
                            id: row.id || row.Id || ''
                        });
                    }));
                }).fail(function () { respond([]); });
            },
            select: function (event, ui) {
                event.preventDefault();
                input.value = ui.item.value;
                target.value = ui.item.id;
                Object.keys(ui.item).forEach(function (key) {
                    if (key !== 'label' && key !== 'value' && key !== 'id') input.dataset[key] = ui.item[key] ?? '';
                });
                target.dispatchEvent(new Event('change', { bubbles: true }));
                input.dispatchEvent(new CustomEvent('master-autocomplete-selected', { bubbles: true, detail: ui.item }));
            },
            change: function (_event, ui) {
                if (!ui.item && input.value.trim() === '') {
                    target.value = '';
                    target.dispatchEvent(new Event('change', { bubbles: true }));
                }
            }
        });

        input.addEventListener('input', function () {
            input.dataset.address = '';
            input.dataset.semiWholeSaleMargin = '';
            input.dataset.retailMargin = '';
            if (target.value) {
                target.value = '';
                target.dispatchEvent(new Event('change', { bubbles: true }));
            }
        });

        input.addEventListener('focus', function () {
            if (input.dataset.minLength === '0' && !input.value) jQuery(input).autocomplete('search', '');
        });
        input.addEventListener('keydown', function (event) {
            if (event.key === 'Enter' && !target.value) event.preventDefault();
        });
        input.addEventListener('blur', function () {
            if (input.dataset.allowFreeText !== 'true' && input.value.trim() && !target.value) input.value = '';
        });
        if (parent) {
            parent.addEventListener('change', function () {
                if (target.value) {
                    target.value = '';
                    input.value = '';
                }
            });
        }
        instance.autocomplete('instance')._renderItem = function (ul, item) {
            return jQuery('<li>').append(jQuery('<div>').text(item.label)).appendTo(ul);
        };
    }

    document.addEventListener('DOMContentLoaded', function () {
        document.querySelectorAll('[data-master-autocomplete]').forEach(initialize);
    });
})();
