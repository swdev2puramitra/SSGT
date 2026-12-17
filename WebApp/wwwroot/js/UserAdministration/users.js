(function () {
    'use strict';

    var page = document.querySelector('.user-administration-page');
    var form = document.getElementById('userForm');
    if (!page || !form || !window.TabulatorHelper) return;

    var message = document.getElementById('userFormMessage');
    var grid;
    var token = document.querySelector('input[name="__RequestVerificationToken"]')?.value || '';

    function showMessage(text, isError) {
        message.textContent = text || '';
        message.className = text ? 'alert ' + (isError ? 'alert-danger' : 'alert-success') : 'alert d-none';
    }

    function requestJson(response) {
        return response.text().then(function (text) {
            var result = null;
            try { result = text ? JSON.parse(text) : null; }
            catch (_error) { throw new Error('The server returned an invalid response. Refresh the page and sign in again if needed.'); }
            if (!response.ok) throw new Error(result && result.message ? result.message : 'Request failed (' + response.status + ').');
            return result;
        });
    }

    function clearForm() {
        form.reset();
        document.getElementById('userId').value = '';
        document.getElementById('userPassword').value = '';
        document.getElementById('userPasswordConfirm').value = '';
        var activeStatus = form.querySelector('input[name="userStatus"][value="true"]');
        if (activeStatus) activeStatus.checked = true;
        showMessage('', false);
    }

    function editUser(user) {
        document.getElementById('userId').value = user.userId;
        document.getElementById('userName').value = user.userName || '';
        document.getElementById('contactNo').value = user.contactNo || '';
        document.getElementById('roleId').value = String(user.roleId || '');
        var status = form.querySelector('input[name="userStatus"][value="' + (user.isActive ? 'true' : 'false') + '"]');
        if (status) status.checked = true;
        document.getElementById('userPassword').value = '';
        document.getElementById('userPasswordConfirm').value = '';
        showMessage('Editing ' + user.userName + '. Leave password blank to keep it unchanged.', false);
        document.getElementById('userName').focus();
    }

    function deleteUser(user) {
        if (!window.confirm('Delete user "' + user.userName + '"? This cannot be undone.')) return;
        fetch(page.dataset.deleteUrl, {
            method: 'POST',
            headers: { 'Content-Type': 'application/json', 'RequestVerificationToken': token, 'Accept': 'application/json' },
            body: JSON.stringify(user.userId)
        }).then(requestJson).then(function (result) {
            showMessage(result && result.message ? result.message : 'User deleted.', false);
            grid.replaceData();
        }).catch(function (error) { showMessage(error.message || 'Unable to delete user.', true); });
    }

    function actionButton(title, className, callback) {
        return function (cell) {
            var button = document.createElement('button');
            button.type = 'button';
            button.className = className;
            button.textContent = title;
            button.addEventListener('click', function (event) {
                event.stopPropagation();
                callback(cell.getRow().getData());
            });
            return button;
        };
    }

    window.TabulatorHelper.createTabulator('#usersGrid', {
        ajaxURL: page.dataset.usersUrl,
        ajaxConfig: 'GET',
        layout: 'fitColumns',
        pagination: true,
        paginationMode: 'local',
        paginationSize: 20,
        paginationSizeSelector: [20, 50, 100],
        placeholder: 'No users found.',
        columns: [
            { title: 'User Id', field: 'userId', width: 90 },
            { title: 'User Name', field: 'userName', minWidth: 170 },
            { title: 'Contact No', field: 'contactNo', width: 150 },
            { title: 'Role Name', field: 'roleName', minWidth: 150 },
            { title: 'Status', field: 'isActive', width: 110, formatter: function (cell) { return cell.getValue() ? 'Active' : 'Inactive'; } },
            { title: 'Edit', width: 90, headerSort: false, hozAlign: 'center', formatter: actionButton('Edit', 'btn btn-sm btn-outline-primary', editUser) },
            { title: 'Delete', width: 100, headerSort: false, hozAlign: 'center', formatter: actionButton('Delete', 'btn btn-sm btn-outline-danger', deleteUser) }
        ]
    }).then(function (table) {
        grid = table;
        form.addEventListener('submit', function (event) {
            event.preventDefault();
            showMessage('', false);

            var userId = document.getElementById('userId').value;
            var password = document.getElementById('userPassword').value;
            var confirmPassword = document.getElementById('userPasswordConfirm').value;
            if (!document.getElementById('userName').value.trim()) return showMessage('Enter a user name.', true);
            if (!/^\d{1,15}$/.test(document.getElementById('contactNo').value.trim())) return showMessage('Enter a valid numeric contact number.', true);
            if (!document.getElementById('roleId').value) return showMessage('Select a role.', true);
            if (!userId && !password) return showMessage('Enter a password for the new user.', true);
            if ((password || confirmPassword) && password !== confirmPassword) return showMessage('Password and re-type password do not match.', true);
            if ((password || confirmPassword) && typeof window.hex_sha256 !== 'function') return showMessage('Password security could not be initialized. Refresh the page and try again.', true);

            var status = form.querySelector('input[name="userStatus"]:checked');
            var payload = {
                userId: userId ? Number(userId) : null,
                userName: document.getElementById('userName').value.trim(),
                contactNo: document.getElementById('contactNo').value.trim(),
                roleId: Number(document.getElementById('roleId').value),
                isActive: !!status && status.value === 'true',
                password: password ? window.hex_sha256(password) : '',
                confirmPassword: confirmPassword ? window.hex_sha256(confirmPassword) : ''
            };
            var saveButton = document.getElementById('saveUser');
            saveButton.disabled = true;
            fetch(page.dataset.saveUrl, {
                method: 'POST',
                headers: { 'Content-Type': 'application/json', 'RequestVerificationToken': token, 'Accept': 'application/json' },
                body: JSON.stringify(payload)
            }).then(requestJson).then(function (result) {
                showMessage(result && result.message ? result.message : 'User saved successfully.', false);
                clearForm();
                grid.replaceData();
            }).catch(function (error) {
                showMessage(error.message || 'Unable to save user.', true);
            }).finally(function () { saveButton.disabled = false; });
        });

        document.getElementById('clearUserForm').addEventListener('click', clearForm);
    }).catch(function (error) {
        showMessage('Unable to load users.', true);
        console.error('User administration grid initialization failed.', error);
    });
})();
