# Rancangan API Kasir NcPulsa

Status: DRAFT — mendukung dua metode pembayaran (tunai dan saldo member). Belum diimplementasikan dan belum mengubah Worker/D1 produksi.

## Tujuan

Menyediakan transaksi loket untuk aplikasi Windows native, dengan identitas karyawan yang tercatat di server. Aplikasi Windows hanya menjadi klien; aturan akses, harga, saldo, status transaksi, dan audit wajib divalidasi server-side.

## Metode pembayaran yang disetujui untuk rancangan

Aplikasi kasir akan menyediakan **dua pilihan pembayaran**:

1. **Tunai** — pelanggan menyerahkan uang kepada kasir. Transaksi dicatat sebagai penerimaan tunai dan tidak boleh memotong wallet member.
2. **Saldo member** — transaksi ditautkan ke akun member dan saldo wallet member hanya boleh dipotong setelah otorisasi pelanggan diverifikasi oleh server.

Kedua metode memiliki pencatatan pembayaran, laporan, dan rekonsiliasi terpisah. Kasir tidak boleh mengubah saldo member secara manual. Untuk pembayaran saldo member, jangan meminta atau menyimpan password member di aplikasi kasir; perlu mekanisme persetujuan/otorisasi singkat dari member yang diverifikasi server (misalnya QR/token sekali pakai dari aplikasi member). Mekanisme final harus dirancang dan diuji sebelum implementasi.

## Prinsip keselamatan

- Jangan memakai endpoint pembelian member `POST /api/member/transactions` untuk penjualan tunai. Endpoint tersebut memotong saldo wallet member.
- Jangan membuat transaksi saldo member dengan menyamar sebagai sesi member melalui aplikasi kasir.
- Jangan menganggap menyembunyikan menu di aplikasi sebagai kontrol keamanan. Setiap endpoint harus memeriksa role dan permission di server.
- Jangan menyimpan password provider, API key, atau rahasia server di aplikasi Windows.
- Jangan mengubah endpoint produksi yang sudah dipakai panel web dan APK. Tambahkan endpoint kasir secara terpisah dan kompatibel.
- Setiap permintaan transaksi harus memiliki idempotency key agar klik ganda atau retry jaringan tidak membuat transaksi ganda.
- Harga jual dan harga modal dihitung/diambil oleh server, bukan dipercaya dari nilai yang dikirim klien.
- Semua perubahan status, pembayaran, refund, dan tindakan manual harus tercatat dalam audit log.

## Role yang direncanakan

| Role | Hak akses |
|---|---|
| Super Admin | Semua fitur dan pengelolaan karyawan |
| Kasir | Transaksi loket, cetak struk, dan riwayat transaksi miliknya |
| Supervisor (opsional) | Pantau transaksi dan laporan outlet tanpa akses rahasia provider |

Role Kasir belum tersedia pada seed role backend saat audit. Role dan permission harus dibuat melalui migrasi terencana, bukan dengan mengubah role yang sudah ada secara diam-diam.

## Endpoint yang diusulkan

Semua endpoint di bawah masih rancangan dan belum tersedia di server.

### Autentikasi dan sesi

- `POST /api/cashier/auth/login` — autentikasi akun karyawan.
- `GET /api/cashier/auth/me` — identitas karyawan, role, dan permission sesi.
- `POST /api/cashier/auth/logout` — tutup sesi.
- `POST /api/admin/cashiers` — admin membuat akun kasir.
- `PATCH /api/admin/cashiers/:id/status` — admin mengaktifkan/menonaktifkan kasir.

### Katalog dan transaksi

- `GET /api/cashier/catalog` — produk yang boleh dijual kasir beserta harga jual final.
- `POST /api/cashier/transactions` — membuat transaksi dengan validasi server dan metode pembayaran `cash` atau `member_wallet`.
- `POST /api/cashier/member-payment/authorize` — memvalidasi token persetujuan member sekali pakai; tidak menerima password member.
- `GET /api/cashier/transactions/:id` — detail transaksi yang boleh dilihat kasir terkait.
- `GET /api/cashier/transactions` — riwayat dengan filter tanggal/status; kasir hanya melihat miliknya.
- `POST /api/cashier/transactions/:id/recheck` — pemeriksaan status sesuai permission dan aturan provider.

### Laporan dan audit

- `GET /api/admin/cashiers/:id/summary` — ringkasan penjualan kasir.
- `GET /api/admin/cashier-reports` — laporan lintas kasir, termasuk pemisahan tunai dan saldo member.
- `GET /api/admin/audit-logs` — riwayat login, logout, transaksi, perubahan akun, dan tindakan administratif.

## Kontrak transaksi (rancangan)

Contoh pembayaran tunai:

```json
{
  "idempotency_key": "UUID",
  "product_id": "ID_PRODUK",
  "destination": "NOMOR_TUJUAN",
  "payment_method": "cash",
  "cash_received": 20000
}
```

Contoh pembayaran saldo member:

```json
{
  "idempotency_key": "UUID",
  "product_id": "ID_PRODUK",
  "destination": "NOMOR_TUJUAN",
  "payment_method": "member_wallet",
  "member_authorization_token": "TOKEN_SEKALI_PAKAI"
}
```

Nilai nominal di atas hanya contoh format. Server tetap menentukan harga final dari katalog; nominal uang tunai yang diterima divalidasi terhadap total tagihan dan kembalian dihitung server.

Server wajib:
1. Memastikan sesi kasir aktif dan memiliki permission transaksi.
2. Memastikan produk aktif dan boleh dijual melalui loket.
3. Mengambil harga jual dan modal dari sumber server.
4. Untuk tunai: memvalidasi uang diterima, mencatat kas masuk/kembalian, dan tidak menyentuh wallet member.
5. Untuk saldo member: memverifikasi otorisasi pelanggan sekali pakai, memastikan saldo cukup, lalu melakukan debit secara atomik satu kali.
6. Membuat satu transaksi unik berdasarkan idempotency key.
7. Mengirim transaksi ke provider melalui integrasi server yang sudah ada dan aman.
8. Menyimpan identitas kasir, metode pembayaran, nilai penjualan, modal, laba, status pembayaran, status provider, serta jejak perubahan.
9. Mengembalikan status dan data struk tanpa membocorkan kredensial provider.

## Data yang perlu dirancang sebelum migrasi

- Relasi transaksi ke `cashier_id` (atau identitas admin/karyawan yang terautentikasi).
- `payment_method` (`cash` / `member_wallet`), status pembayaran, nominal tunai diterima, dan kembalian.
- Referensi otorisasi member sekali pakai untuk transaksi wallet; jangan simpan password member.
- `idempotency_key` dengan unique constraint.
- Identitas workstation/PC yang bersifat label terdaftar, bukan bukti autentikasi.
- Audit log terpisah untuk login/logout dan aksi administratif.
- Aturan refund, transaksi gagal, pending, dan rekonsiliasi pembayaran. Refund wallet harus kembali ke wallet member yang sama; pembatalan tunai harus dicatat sebagai pengembalian kas.

Nama kolom dan bentuk migrasi final harus disesuaikan setelah audit ulang skema D1 terkini.

## Rencana implementasi bertahap

1. Rancang alur otorisasi member untuk pembayaran wallet dan prosedur penerimaan tunai.
2. Desain migrasi D1 dan permission tanpa mengganggu role lama.
3. Implementasi endpoint kasir terpisah di branch pengembangan.
4. Pengujian dengan database/staging terpisah: transaksi tunai, transaksi wallet, saldo tidak cukup, token otorisasi kedaluwarsa/dipakai ulang, sukses, gagal, pending, retry, klik ganda, logout, akun dinonaktifkan, dan akses lintas kasir.
5. Uji integrasi Windows native.
6. Review kompatibilitas sebelum rilis produksi dengan persetujuan eksplisit.

## Batas pekerjaan saat ini

Dokumen ini hanya rancangan. Tidak ada migrasi D1, perubahan Worker produksi, transaksi provider, ataupun perubahan APK/panel web yang dilakukan.
