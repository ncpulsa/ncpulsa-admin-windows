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


## Pembaruan 10 Desember 2026 — modul administrasi Windows

Ditambahkan menu desktop berikut pada branch pengembangan:

| Modul | Data/API yang dipakai | Aksi |
|---|---|---|
| Kelola Member | `GET /api/users` | Edit nama, email, telepon, level, dan status melalui `PATCH /api/users/:id` |
| Saldo | `GET /api/wallets` | Kredit/debit saldo dengan nominal dan alasan wajib melalui `POST /api/wallet/adjust`; saldo diproses atomik oleh server |
| Produk | `GET /api/products` | Tambah produk melalui `POST /api/products`; edit nama, brand, modal, harga jual, status, dan mode harga melalui `PATCH /api/products/:id` |
| Harga | `GET /api/pricing/rules` | Tambah/ganti aturan default, level, produk, kategori, atau brand melalui `POST /api/pricing/rules` |
| Provider | `GET /api/provider/digiflazz/status`, `control`, `credentials`, dan `/api/provider/catalog/credentials` | Pantau status koneksi, sakelar produksi, dan status kredensial tanpa menampilkan secret atau mengubah sakelar produksi |

### Batasan yang harus dipahami
- Modul memakai endpoint admin yang sudah ada pada source backend saat audit; build Windows membuktikan kompilasi, bukan membuktikan seluruh endpoint aktif pada Worker produksi.
- Menu dan endpoint tetap tunduk pada permission server: `users.manage`, `wallet.manage`, `products.manage`, dan `provider.manage`. Super Admin mengikuti otorisasi server.
- Riwayat ledger saldo belum memiliki endpoint baca khusus yang terverifikasi pada source yang diperiksa; halaman saldo menampilkan saldo saat ini dan melakukan penyesuaian beralasan, bukan mengarang riwayat.
- Kelola provider sengaja read-only pada desktop. Mengganti API key, webhook secret, atau mengaktifkan mode produksi tidak dilakukan dari aplikasi ini.
- Data member/produk ditampilkan maksimal 100 baris per pemuatan. Pencarian server-side tersedia untuk saldo; endpoint daftar member/produk saat ini belum menyediakan parameter pencarian.
- Tidak ada perubahan backend, panel web, APK, Worker, D1, kredensial, migrasi, atau transaksi provider dalam pembaruan Windows ini.


## Konfirmasi deposit member APK

- Menu Windows **Konfirmasi Deposit** hanya muncul untuk akun dengan permission `deposits.manage` (Super Admin mengikuti otorisasi server).
- Daftar permintaan pending menampilkan ID, username/nama/telepon member, nominal, metode, kode referensi, indikator bukti transfer, waktu dibuat, dan kedaluwarsa.
- Tombol **Lihat bukti transfer** mengambil bukti JPG/PNG/PDF melalui endpoint privat yang dilindungi permission dan membukanya dengan aplikasi Windows terkait.
- Tombol **Konfirmasi deposit** meminta verifikasi admin sebelum memanggil endpoint keputusan. Server yang melakukan approval, menambah saldo, menulis wallet ledger, dan mengirim notifikasi ke member.
- Tombol **Tolak deposit** mewajibkan alasan penolakan dan meminta konfirmasi kedua. Saldo tidak bertambah.
- Permintaan yang sudah diproses atau kedaluwarsa tidak boleh disetujui; aturan tersebut ditegakkan oleh endpoint keputusan server.
- API daftar `GET /api/deposits` belum ada pada source backend `main` yang diperiksa. Penambahannya diajukan terpisah melalui [backend PR #198](https://github.com/Ro0TN3T/ncpulsa-admin-panel/pull/198). Menu Windows baru dapat memuat data setelah PR backend ditinjau, digabung, dan Worker produksi diperbarui.
- Tidak ada perubahan pada APK, panel web, Worker aktif, D1, atau saldo member produksi dari pekerjaan ini.
