# Kontrak API Kasir NcPulsa

Status: DRAFT v1 — kontrak untuk implementasi backend terpisah. Seluruh endpoint di bawah belum tersedia di Worker produksi.

## Prinsip umum

- Prefix endpoint: `/api/cashier`.
- Autentikasi memakai sesi karyawan yang dikeluarkan server. Aplikasi desktop tidak menyimpan password provider.
- Setiap request mutasi wajib memiliki CSRF protection yang sesuai mekanisme server, dan server memeriksa role/permission.
- Response transaksi menggunakan harga final server. Klien tidak boleh mengirim harga modal atau menentukan harga jual.
- Kasir hanya dapat membaca transaksi miliknya. Supervisor/Admin dengan permission khusus dapat membaca cakupan yang lebih luas.
- Semua waktu ISO-8601 UTC.
- Semua nominal dalam rupiah integer, bukan floating point.

## Endpoint

| Method | Path | Fungsi |
|---|---|---|
| POST | /api/cashier/auth/login | Login kasir |
| GET | /api/cashier/auth/me | Identitas, role, permission, dan workstation label |
| POST | /api/cashier/auth/logout | Logout |
| GET | /api/cashier/catalog | Produk aktif dan harga loket |
| POST | /api/cashier/member-authorizations | Membuat challenge otorisasi wallet untuk ditampilkan sebagai QR/kode |
| POST | /api/cashier/member-authorizations/consume | Mengikat persetujuan member ke draft sale secara atomik |
| POST | /api/cashier/sales/quote | Validasi tujuan dan membuat quote harga sementara |
| POST | /api/cashier/sales | Membuat penjualan dengan idempotency key |
| GET | /api/cashier/sales | Riwayat transaksi kasir yang sedang login |
| GET | /api/cashier/sales/:id | Detail transaksi sesuai cakupan akses |
| POST | /api/cashier/sales/:id/recheck | Cek status provider berdasarkan referensi transaksi awal |
| GET | /api/admin/cashiers | Daftar akun kasir (permission admin) |
| POST | /api/admin/cashiers | Membuat akun kasir (permission admin) |
| PATCH | /api/admin/cashiers/:id | Ubah status/role sesuai aturan admin |
| GET | /api/admin/cashier-reports | Laporan penjualan lintas kasir |
| GET | /api/admin/cashier-audit | Audit login, logout, pembayaran, refund, dan tindakan admin |

## 1. Katalog

`GET /api/cashier/catalog?category=pulsa&search=telkomsel`

Response contoh:

```json
{
  "items": [
    {
      "product_id": "PRODUCT_ID",
      "name": "Pulsa 10.000",
      "category": "Pulsa",
      "selling_price": 11255,
      "product_type": "prepaid",
      "availability": "available"
    }
  ],
  "updated_at": "2026-12-07T10:00:00.000Z"
}
```

Harga hanya untuk ditampilkan. Saat transaksi dibuat, server wajib mengambil ulang harga dan status produk.

## 2. Quote

`POST /api/cashier/sales/quote`

Request:

```json
{
  "product_id": "PRODUCT_ID",
  "destination": "081234567890"
}
```

Response:

```json
{
  "quote_id": "QUOTE_UUID",
  "product": "Pulsa 10.000",
  "destination_masked": "0812****7890",
  "selling_price": 11255,
  "expires_at": "2026-12-07T10:01:00.000Z"
}
```

Quote tidak mengirim order ke provider dan tidak memotong wallet. Quote harus kedaluwarsa singkat dan harga diverifikasi ulang ketika pembayaran diproses.

## 3. Penjualan tunai

`POST /api/cashier/sales`

Header:
- `Idempotency-Key: <UUID>`

Request:

```json
{
  "quote_id": "QUOTE_UUID",
  "payment_method": "cash",
  "cash_received": 20000,
  "workstation_label": "LOKET-01"
}
```

Server memeriksa uang diterima minimal sebesar total, menghitung kembalian, menyimpan kas masuk, lalu menjalankan alur provider yang aman. Endpoint ini tidak boleh menyentuh `wallets` atau `wallet_ledger`.

## 4. Penjualan saldo member

`POST /api/cashier/sales`

Header:
- `Idempotency-Key: <UUID>`

Request:

```json
{
  "quote_id": "QUOTE_UUID",
  "payment_method": "member_wallet",
  "member_authorization_id": "AUTHORIZATION_UUID",
  "workstation_label": "LOKET-01"
}
```

Server memverifikasi challenge yang telah disetujui member, keterikatan quote, masa berlaku, dan status belum dipakai. Konsumsi otorisasi, debit wallet, ledger, dan pencatatan sale harus memiliki jaminan atomik/idempotent. Jangan pernah meminta password member kepada kasir.

## 5. Status dan idempotensi

Contoh response sale:

```json
{
  "sale_id": "SALE_UUID",
  "payment_method": "cash",
  "payment_status": "paid",
  "selling_price": 11255,
  "cash_received": 20000,
  "change_amount": 8745,
  "provider_status": "pending",
  "sale_status": "pending",
  "created_at": "2026-12-07T10:00:00.000Z"
}
```

Mengirim ulang idempotency key yang sama oleh kasir yang sama harus mengembalikan sale yang sama, bukan membuat order provider kedua. Kunci yang sama dengan payload berbeda harus ditolak sebagai konflik.

Status provider:
- `not_submitted`
- `pending`
- `success`
- `failed`

Status sale:
- `created`
- `paid`
- `submitted`
- `pending`
- `success`
- `failed`
- `cancelled`
- `refunded`

Status pembayaran:
- `unpaid`
- `paid`
- `refunded`

Jangan menyamakan provider sukses dengan pembayaran tunai diterima; keduanya merupakan status terpisah.

## 6. Error HTTP minimum

| HTTP | Kode contoh | Makna |
|---|---|---|
| 400 | INVALID_REQUEST | Format request tidak valid |
| 401 | AUTH_REQUIRED | Sesi tidak valid |
| 403 | PERMISSION_DENIED | Role tidak berwenang |
| 404 | PRODUCT_OR_SALE_NOT_FOUND | Data tidak ditemukan / di luar cakupan |
| 409 | IDEMPOTENCY_CONFLICT | Key dipakai untuk payload berbeda / state konflik |
| 410 | QUOTE_EXPIRED / AUTHORIZATION_EXPIRED | Quote atau otorisasi kedaluwarsa |
| 422 | INSUFFICIENT_WALLET / CASH_SHORT | Saldo kurang atau uang tunai kurang |
| 429 | RATE_LIMITED | Terlalu banyak request |
| 503 | PROVIDER_UNAVAILABLE | Provider belum dapat diproses; jangan membuat order duplikat |

Response error tidak boleh mengandung password, token mentah, secret provider, atau payload kredensial.

## 7. Permission yang diusulkan

- `cashier.sell`: membuat quote dan transaksi loket.
- `cashier.history.self`: melihat transaksi sendiri.
- `cashier.recheck.self`: cek ulang transaksi sendiri jika aman.
- `cashiers.manage`: membuat, mengubah, dan menonaktifkan akun kasir.
- `cashier.reports.all`: melihat laporan lintas kasir.
- `cashier.audit.read`: melihat audit log kasir.

Role Kasir tidak diberi `provider.manage`, `products.manage`, `settings.manage`, `wallet.manage`, atau `users.manage`.

## 8. Refund dan rekonsiliasi

- Refund wallet harus mengkredit kembali member yang sama dengan referensi ledger unik; tidak boleh dilakukan dua kali.
- Refund tunai harus mencatat nominal pengembalian dan actor yang menyetujui.
- Pending provider tidak otomatis berarti gagal. Cek ulang menggunakan referensi awal.
- Transaksi gagal provider setelah pembayaran diterima harus masuk antrean refund/review yang dapat diaudit.
- Perlu batasan role untuk menyetujui refund dan audit alasan refund.

## 9. Keputusan teknis yang masih wajib sebelum implementasi

1. Mekanisme challenge QR/token dari aplikasi member dan cara mengikatnya ke quote.
2. Strategi transaksi atomik D1 untuk debit wallet, konsumsi authorization, idempotency, dan sale.
3. Cara mengadaptasi service Digiflazz agar mendukung transaksi loket tanpa mengubah perilaku transaksi member.
4. Apakah endpoint desktop memerlukan CORS origin khusus atau jalur native-client dengan CSRF/session yang benar. Jangan menganggap Origin web panel yang dipalsukan oleh HttpClient sebagai desain final.
5. Kebijakan refund tunai/wallet dan siapa yang boleh menyetujui.

Tidak ada endpoint yang dianggap aktif hanya karena tercantum di dokumen ini.
