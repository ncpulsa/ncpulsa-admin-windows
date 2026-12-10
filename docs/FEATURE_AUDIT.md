# Audit Kelengkapan Fitur NcPulsa Admin Windows

Tanggal audit: 10 Desember 2026  
Cakupan: source pada branch `remove-demo-login-live-auth-only`, bukan uji runtime Windows atau verifikasi deployment backend.

## Ringkasan

**Belum seluruh fitur operasional tersedia.** Aplikasi desktop sudah memiliki banyak halaman administrasi dan pembacaan data, tetapi transaksi kasir nyata masih dikunci. Keberadaan tombol, DTO, atau method HTTP di client tidak membuktikan endpoint tersedia di Worker produksi.

## Fitur yang sudah ada pada source desktop

| Fitur | Status source | Batasan |
|---|---|---|
| Login akun admin/kasir | Ada | Memakai sesi cookie admin yang ada; belum device authorization |
| Dashboard admin | Ada | Ringkasan read-only dari API dashboard |
| Riwayat transaksi member | Ada | Read-only, paginasi server |
| Katalog produk kasir | Ada | Hanya pratinjau harga; input transaksi tetap nonaktif |
| Pengelolaan akun kasir | Ada | Membuat akun, ubah nama, aktif/nonaktif; bergantung endpoint backend |
| Aktivitas karyawan | Ada | Membaca audit log terbaru |
| Penjualan seluruh kasir | Ada | Filter tanggal/status/kasir dan paginasi; bergantung endpoint backend |
| Laporan seluruh kasir | Ada | Ringkasan omzet/laba/shift dan cetak/simpan PDF |
| Ekspor penjualan CSV | Ada | Paginasi penuh dengan validasi jumlah/ID dan mitigasi formula spreadsheet |
| Shift kasir | Ada | Buka/tutup/riwayat; belum terbukti terhubung ke backend produksi |
| Cetak struk riwayat kasir | Ada | Hanya transaksi berstatus sukses |
| Cetak ulang dari daftar penjualan admin | Ditambahkan pada audit ini | Hanya transaksi sukses; mengambil data dari penjualan kasir yang dipilih |

## Fitur yang belum lengkap / belum aman diaktifkan

| Fitur | Status | Pekerjaan yang masih dibutuhkan |
|---|---|---|
| Autentikasi perangkat desktop | Belum ada | Device authorization, persetujuan admin, token berumur pendek, refresh rotation, daftar dan pencabutan perangkat |
| Transaksi prabayar kasir | Terkunci | Backend POS tervalidasi, quote, pembayaran, idempotency, settlement, recheck dan refund |
| Pembayaran saldo member dari loket | Terkunci | Persetujuan satu kali dari perangkat member, terikat quote/nominal/kasir dan debit atomik |
| Inquiry dan pembayaran pascabayar | Terkunci | Uji integrasi inquiry, konfirmasi snapshot, pembayaran idempotent, recheck dan struk |
| Riwayat transaksi kasir produksi | Belum terverifikasi | Endpoint backend harus tersedia dan diuji dengan pembatasan owner |
| Penutupan shift dengan transaksi pending/unknown | Belum terverifikasi | Backend harus menolak penutupan sampai semua penjualan direkonsiliasi |
| Menu cetak struk umum admin | Sebagian | Sekarang tersedia dari daftar penjualan kasir; bukan dari riwayat transaksi member |
| Kelola member, saldo, deposit/withdraw | Belum ada di desktop | Perlu cakupan produk, permission, API dan aturan audit yang disepakati |
| Kelola produk, harga, kategori, provider dan konfigurasi | Belum ada di desktop | Perlu desain modul admin dan endpoint khusus; rahasia provider tidak boleh dikirim ke client |
| Pengaturan perangkat / sesi desktop | Belum ada | Menunggu backend device authorization dan endpoint revoke |

## Perubahan yang ditambahkan dalam audit ini

1. Menghapus sisa cabang Mode Demo di `MainWindow`, bukan hanya menyembunyikan tombol login.
2. Menambahkan aksi **Cetak Struk Terpilih** pada daftar penjualan seluruh kasir. Aksi hanya aktif untuk transaksi berstatus `success`; transaksi pending/unknown/failed ditolak.
3. Menampilkan menu cetak struk admin hanya bagi akun yang memiliki permission `cashier.reports.all`.
4. Menambahkan workflow GitHub Actions Windows untuk restore, validasi XAML, publish EXE .NET 10 x64, dan menyimpan artifact build.
5. Memperbarui instruksi build dan checklist agar tidak lagi meminta uji Mode Demo.

## Gerbang sebelum penggunaan produksi

- Build workflow Windows harus sukses dan EXE diuji pada Windows 10/11 x64.
- Login diuji dengan akun admin dan kasir terpisah.
- Endpoint dan permission backend harus diverifikasi, bukan hanya diuji dari tampilan.
- Device authorization dan revoke harus tersedia sebelum desktop dipakai di banyak komputer.
- POS prabayar/pascabayar harus lulus unit test, integrasi D1 staging, idempotency, timeout, pending/unknown, refund, dan rekonsiliasi.
- Uji cetak struk pada printer thermal 58 mm, 80 mm, dan printer Windows biasa.
- Tidak boleh menjalankan migration atau deploy Worker/D1 produksi dari pekerjaan desktop ini tanpa persetujuan eksplisit.

## Dampak sistem lain

Perubahan audit ini hanya menyentuh repository Windows. Tidak ada perubahan pada panel web, APK Android, Cloudflare Worker, D1, kredensial Digiflazz, atau transaksi produksi.
