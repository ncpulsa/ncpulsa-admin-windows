# Audit Integrasi Backend NcPulsa

Audit ini bersifat read-only. Tidak ada perubahan pada Worker, D1, panel web, APK, atau kredensial produksi.

## Yang sudah ada di backend saat audit
- Admin login: `POST /api/auth/login` dengan `username` dan `password`.
- Profil sesi: `GET /api/auth/me`.
- Logout: `POST /api/auth/logout`.
- Ringkasan dashboard: `GET /api/dashboard`.
- Daftar produk, pengguna, dan transaksi melalui route admin yang dilindungi autentikasi dan permission.
- Pembelian member: `POST /api/member/transactions`; sesi dan wallet yang digunakan adalah milik akun member.
- Pembelian member menghitung harga efektif, memotong wallet member, membuat transaksi pending, lalu mengirim permintaan ke Digiflazz.
- Admin memiliki pemeriksaan ulang transaksi; itu bukan endpoint penjualan kasir.

## Kesenjangan untuk aplikasi kasir Windows
- Seed role saat ini berisi Super Admin, Admin produk, Admin transaksi, Admin deposit, Admin pelanggan, dan Admin laporan. Belum ada role Kasir khusus.
- Tabel `transactions` memakai `user_id` sebagai pemilik transaksi. Belum ditemukan kolom `cashier_id`, `employee_id`, `outlet_id`, atau `workstation_id`.
- Endpoint pembelian member memotong wallet member. Tidak boleh dipakai diam-diam sebagai transaksi tunai loket.
- Belum ada endpoint khusus untuk penjualan kasir, pencatatan uang tunai, pembatalan/refund kasir, atau laporan per kasir.
- Menyembunyikan menu di WPF saja tidak cukup. Semua hak kasir harus divalidasi di Worker sebelum endpoint penjualan dibuat.

## Kontrak backend yang dibutuhkan sebelum penjualan kasir aktif
1. Akun karyawan terpisah dari akun member, dengan role Kasir dan status aktif/nonaktif.
2. Login karyawan dan sesi server dengan identitas karyawan.
3. Endpoint quote produk yang mengembalikan harga jual resmi yang akan ditagih.
4. Endpoint membuat penjualan yang idempotent dan mencatat kasir, komputer/loket, tujuan, produk, harga, biaya, laba, dan metode pembayaran.
5. Aturan pembayaran tunai atau saldo harus ditentukan sebelum transaksi dibuat.
6. Endpoint riwayat kasir hanya mengembalikan transaksi milik kasir tersebut; admin dapat melihat seluruh kasir sesuai izin.
7. Audit log login, logout, transaksi, pembatalan, dan tindakan admin.
8. Rekonsiliasi status provider tetap memakai referensi transaksi yang sama dan mekanisme settlement yang sudah ada.

## Status aplikasi Windows
- Client login admin dan dashboard read-only telah ditambahkan.
- Cookie sesi hanya disimpan dalam memori proses.
- Fungsi transaksi kasir sengaja belum dibuat/diaktifkan sampai kontrak backend disetujui.
- Build dan uji runtime Windows masih harus dilakukan di PC Windows dengan .NET 10 SDK.
