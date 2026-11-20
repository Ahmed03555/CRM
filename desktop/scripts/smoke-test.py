#!/usr/bin/env python3
"""Smoke test a FRESH local server. Keys stay in local files and are never printed."""
import argparse
import json
import pathlib
import shlex
import sqlite3
import subprocess
import tempfile
import urllib.error
import urllib.request
import uuid
from decimal import Decimal


def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument('--url', default='http://127.0.0.1:5281')
    p.add_argument('--license-tool', required=True, help='Command to run the owner CLI')
    p.add_argument('--owner-key', required=True, type=pathlib.Path)
    args = p.parse_args()
    count = 0

    def call(method, route, body=None, token=None, expect=200):
        nonlocal count
        data = json.dumps(body).encode() if body is not None else None
        headers = {'Content-Type': 'application/json'}
        if token:
            headers['Authorization'] = 'Bearer ' + token
        request = urllib.request.Request(args.url.rstrip('/') + route, data=data, headers=headers, method=method)
        try:
            response = urllib.request.urlopen(request, timeout=20)
        except urllib.error.HTTPError as error:
            response = error
        status = response.status
        raw = response.read()
        assert status == expect, f'{method} {route}: got {status}, expected {expect}; {raw.decode(errors="replace")}'
        count += 1
        if not raw:
            return None
        try:
            return json.loads(raw)
        except (json.JSONDecodeError, UnicodeDecodeError):
            return raw

    status = call('GET', '/api/status')
    assert not status['configured'], 'Smoke test requires a fresh isolated database.'
    public_key = call('GET', '/api/owner-public-key').decode()
    password = 'SmokeOnlyPassword7!'
    call('POST', '/api/setup', {'username': 'owner', 'password': password, 'businessName': 'متجر اختبار الدمج', 'publicKeyPem': public_key})
    owner = call('POST', '/api/auth/login', {'username': 'owner', 'password': password, 'deviceId': 'device-owner'})['token']
    assert call('GET', '/api/business', token=owner)['name'] == 'متجر اختبار الدمج'
    call('POST', '/api/products', {}, owner, expect=403)
    status = call('GET', '/api/license')
    with tempfile.TemporaryDirectory(prefix='mizan-smoke-') as folder:
        key_file = pathlib.Path(folder) / 'activation.txt'
        subprocess.run(shlex.split(args.license_tool) + ['issue', '--private', str(args.owner_key), '--installation', status['installationId'], '--customer', 'عميل اختبار', '--plan', 'month', '--devices', '2', '--out', str(key_file)], check=True, capture_output=True)
        call('POST', '/api/activate', {'key': key_file.read_text().strip()}, owner)
    call('POST', '/api/users', {'username': 'cashier', 'password': password, 'role': 'cashier'}, owner)
    cashier = call('POST', '/api/auth/login', {'username': 'cashier', 'password': password, 'deviceId': 'device-cashier'})['token']
    call('POST', '/api/auth/login', {'username': 'cashier', 'password': password, 'deviceId': 'device-third'}, expect=401)
    call('POST', '/api/products', {}, cashier, expect=403)
    branch, customer, supplier, product = [uuid.uuid4().hex for _ in range(4)]
    call('POST', '/api/branches', {'id': branch, 'name': 'الفرع الرئيسي', 'address': ''}, owner)
    call('POST', '/api/customers', {'id': customer, 'name': 'عميل الاختبار', 'phone': '01012345678', 'email': '', 'address': ''}, cashier)
    call('POST', '/api/suppliers', {'id': supplier, 'name': 'مورد الاختبار', 'phone': '', 'address': ''}, owner)
    call('POST', '/api/products', {'id': product, 'name': 'منتج اختبار', 'barcode': 'SMOKE-1', 'category': 'عام', 'salePrice': 100, 'costPrice': 60, 'stock': 10, 'reorderLevel': 2, 'taxPercent': 14, 'unit': 'قطعة'}, owner)
    request = {'requestId': uuid.uuid4().hex, 'branchId': branch, 'customerId': customer, 'lines': [{'productId': product, 'quantity': 2, 'discountPercent': 10}], 'paid': 100, 'paymentMethod': 'نقدي', 'notes': 'اختبار'}
    call('POST', '/api/invoices', {**request, 'requestId': uuid.uuid4().hex, 'paid': -0.001}, cashier, expect=400)
    invoice = call('POST', '/api/invoices', request, cashier)
    assert Decimal(str(invoice['total'])) == Decimal('205.20')
    again = call('POST', '/api/invoices', request, cashier)
    assert again['id'] == invoice['id']
    snapshot = call('GET', '/api/snapshot', token=owner)
    assert len(snapshot['invoices']) == 1
    assert next(item for item in snapshot['products'] if item['id'] == product)['stock'] == 8
    call('POST', '/api/payments', {'invoiceId': invoice['id'], 'amount': 200}, owner, expect=400)
    call('POST', '/api/invoices/' + invoice['id'] + '/return', {}, cashier)
    call('POST', '/api/invoices/' + invoice['id'] + '/return', {}, cashier, expect=400)
    purchase = {'requestId': uuid.uuid4().hex, 'branchId': branch, 'supplierId': supplier, 'lines': [{'productId': product, 'quantity': 5, 'unitCost': 55}], 'paid': 200, 'notes': ''}
    call('POST', '/api/purchases', {**purchase, 'requestId': uuid.uuid4().hex, 'paid': -1}, owner, expect=400)
    call('POST', '/api/purchases', purchase, owner)
    snapshot = call('GET', '/api/snapshot', token=cashier)
    assert next(item for item in snapshot['products'] if item['id'] == product)['stock'] == 15
    backup = call('POST', '/api/backup', {}, owner)
    assert backup.startswith(b'SQLite format 3')
    with tempfile.TemporaryDirectory(prefix='mizan-backup-check-') as folder:
        db = pathlib.Path(folder) / 'backup.sqlite'
        db.write_bytes(backup)
        with sqlite3.connect(db) as connection:
            assert connection.execute('PRAGMA integrity_check').fetchone()[0] == 'ok'
    call('POST', '/api/auth/logout', {}, cashier)
    call('POST', '/api/auth/login', {'username': 'cashier', 'password': password, 'deviceId': 'device-third'})
    print(f'PASS: {count} HTTP checks; activation, device cap, roles, invoice totals/idempotence, stock, return, purchase, consistent backup.')


if __name__ == '__main__':
    main()
