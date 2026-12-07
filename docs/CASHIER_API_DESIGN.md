# Rancangan API Kasir NcPulsa

Status: DRAFT — belum diimplementasikan dan belum mengubah Worker/D1 produksi.

## Tujuan

Menyediakan transaksi loket untuk aplikasi Windows native, dengan identitas karyawan yang tercatat di server. Aplikasi Windows hanya menjadi klien; aturan akses, harga, saldo, status transaksi, dan audit wajib divalidasi server-side.

## Prinsip keselamatan

- Jangan memakai endpoint pembelian member `POST /api/member/transactions` untuk penjualan tunai. Endpoint tersebut memotong saldo wallet member.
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
- `POST /api/cashier/transactions` — membuat transaksi dengan validasi server.
- `GET /api/cashier/transactions/:id` — detail transaksi yang boleh dilihat kasir terkait.
- `GET /api/cashier/transactions` — riwayat dengan filter tanggal/status; kasir hanya melihat miliknya.
- `POST /api/cashier/transactions/:id/recheck` — pemeriksaan status sesuai permission dan aturan provider.

### Laporan dan audit

- `GET /api/admin/cashiers/:id/summary` — ringkasan penjualan kasir.
- `GET /api/admin/cashier-reports` — laporan lintas kasir untuk admin berwenang.
- `GET /api/admin/audit-logs` — riwayat login, logout, transaksi, perubahan akun, dan tindakan administratif.

## Kontrak transaksi (rancangan)

Permintaan konseptual:

```json
{
  "idempotency_key": "UUID",
  "product_id": "ID_PRODUK",
  "destination": "NOMOR_TUJUAN",
  "payment_method": "BELUM_DIPUTUSKAN",
  "member_id": null
}
```

Server wajib:
1. Memastikan sesi kasir aktif dan memiliki permission transaksi.
2. Memastikan produk aktif dan boleh dijual melalui loket.
3. Mengambil harga jual dan modal dari sumber server.
4. Memvalidasi metode pembayaran dan data pelanggan sesuai kebijakan yang telah disetujui.
5. Membuat satu transaksi unik berdasarkan idempotency key.
6. Mengirim transaksi ke provider melalui integrasi server yang sudah ada dan aman.
7. Menyimpan identitas kasir, metode pembayaran, nilai penjualan, modal, laba, status provider, serta jejak perubahan.
8. Mengembalikan status dan data struk tanpa membocorkan kredensial provider.

## Data yang perlu dirancang sebelum migrasi

- Relasi transaksi ke `cashier_id` (atau identitas admin/karyawan yang terautentikasi).
- `payment_method` dan status pembayaran.
- `idempotency_key` dengan unique constraint.
- Identitas workstation/PC yang bersifat label terdaftar, bukan bukti autentikasi.
- Audit log terpisah untuk login/logout dan aksi administratif.
- Aturan refund, transaksi gagal, pending, dan rekonsiliasi pembayaran.

Nama kolom dan bentuk migrasi final harus disesuaikan setelah audit ulang skema D1 terkini dan persetujuan alur pembayaran.

## Keputusan bisnis yang masih terbuka

**Metode pembayaran loket belum diputuskan.** Pilihan yang harus dikonfirmasi:
- Tunai: pelanggan membayar uang kepada kasir; sistem mencatat penerimaan kas dan status pembayaran.
- Saldo member: transaksi dikaitkan dengan akun member dan hanya boleh memotong wallet setelah identitas serta persetujuan pelanggan divalidasi.

Jangan mengaktifkan pembuatan transaksi sebelum keputusan ini dibuat. Jangan menggunakan wallet member sebagai pengganti pencatatan uang tunai.

## Rencana implementasi bertahap

1. Persetujuan model pembayaran dan aturan refund.
2. Desain migrasi D1 dan permission tanpa mengganggu role lama.
3. Implementasi endpoint kasir terpisah di branch pengembangan.
4. Pengujian dengan database/staging terpisah: transaksi sukses, gagal, pending, retry, klik ganda, logout, akun dinonaktifkan, dan akses lintas kasir.
5. Uji integrasi Windows native.
6. Review kompatibilitas sebelum rilis produksi dengan persetujuan eksplisit.

## Batas pekerjaan saat ini

Dokumen ini hanya rancangan. Tidak ada migrasi D1, perubahan Worker produksi, transaksi provider, ataupun perubahan APK/panel web yang dilakukan.
