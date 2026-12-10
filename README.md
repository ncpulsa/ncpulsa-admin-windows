# NcPulsa Admin Windows

Aplikasi desktop native Windows untuk operasional loket NcPulsa dan administrasi karyawan.

## Teknologi
- C# dan WPF (kontrol desktop Windows asli), bukan WebView atau Electron.
- Setiap komputer menjadi client yang terhubung ke backend pusat.
- Build dan packaging lokal di Windows; tidak bergantung pada GitHub Actions.

## Hak akses
- Admin utama: akses administrasi penuh.
- Kasir: transaksi yang diizinkan, cetak struk, dan riwayat miliknya.
- Kasir tidak boleh mengakses harga, kredensial provider, member, atau konfigurasi server.
- Hak akses wajib diperiksa server-side.

## Batas integrasi
Repo ini terpisah dari panel web, aplikasi Android, Cloudflare Worker, dan D1 produksi. Jangan mengubah sistem produksi atau menjalankan migrasi tanpa persetujuan. Audit endpoint, autentikasi, request/response, dan skema sebelum integrasi.

## Build
Target .NET 10 WPF. Build dan packaging EXE dilakukan dari PC Windows dengan .NET 10 SDK.

## Login desktop

Layar awal hanya menyediakan login ke server NcPulsa menggunakan akun admin atau kasir yang terdaftar. Mode Demo lokal telah dihapus; aplikasi tidak membuat sesi atau identitas simulasi. Koneksi internet diperlukan.

**Catatan keamanan:** login desktop saat ini masih memakai sesi cookie admin dan header Origin kompatibilitas. Itu belum menjadi autentikasi perangkat desktop. Jangan gunakan untuk transaksi POS produksi sampai device authorization, pencabutan sesi/perangkat, backend kasir, dan seluruh pengujian rilis selesai.

## Membuat EXE Windows

Di Windows x64 dengan .NET 10 SDK, jalankan `build-release.ps1` dari folder repository. Hasil self-contained EXE berada di `artifacts/win-x64/NcPulsa.Admin.Windows.exe`.

Panduan build dan uji login: [docs/DEMO_TESTING.md](docs/DEMO_TESTING.md).

## Riwayat transaksi desktop

Menu Riwayat Transaksi memakai paginasi server-side 50 baris per halaman, menampilkan rentang dan total data, serta tombol Sebelumnya/Berikutnya. Muat Ulang mengembalikan tampilan ke halaman pertama. Jika pemuatan gagal, posisi halaman yang terakhir berhasil dibaca tetap dipertahankan.

Riwayat yang tampil saat ini adalah **riwayat transaksi member dari API admin yang sudah ada**, bukan riwayat penjualan kasir. Jangan menganggapnya sebagai laporan POS. Riwayat kasir memakai endpoint terpisah `/api/cashier/history` dan baru boleh ditampilkan setelah backend kasir diuji serta diaktifkan dengan persetujuan.

### Checklist uji manual setelah build
1. Login admin dengan akun uji yang memiliki izin membaca transaksi.
2. Buka Riwayat Transaksi; pastikan data dan jumlah total tampil.
3. Klik Berikutnya, lalu Sebelumnya; pastikan rentang data berubah tanpa duplikasi halaman.
4. Ubah filter status dan klik Muat Ulang; pastikan kembali ke halaman pertama.
5. Putuskan koneksi saat memuat halaman; pastikan aplikasi memberi pesan gagal dan tidak melompat ke nomor halaman yang belum berhasil dimuat.
6. Login sebagai kasir; pastikan menu riwayat transaksi member tidak muncul dan hanya riwayat penjualan milik kasir yang tersedia setelah backend kasir diaktifkan.

Build lokal tetap harus dilakukan di PC Windows dengan .NET 10 SDK. Perubahan ini belum dikompilasi di lingkungan kerja saat ini; jangan distribusikan EXE sebelum build dan checklist di atas berhasil.


## Status integrasi kasir

Lapisan `NcPulsaApiClient` sudah memiliki method untuk katalog kasir, pembuatan quote, challenge persetujuan member, commit idempotent, riwayat kasir, resume reservasi `created`, dan pemeriksaan status. Method tersebut juga mencakup administrasi akun kasir, daftar penjualan, laporan, dan aktivitas. Method riwayat kasir kini dihubungkan ke halaman riwayat khusus akun kasir: paginasi, filter status kasir, cek status dengan referensi yang sama, dan pratinjau/cetak struk hanya untuk status sukses. Admin tetap memakai riwayat transaksi member yang lama. Form transaksi baru dan commit penjualan masih terkunci.

Backend kasir saat ini berada di branch pengembangan terpisah:
`Ro0TN3T/ncpulsa-admin-panel` → `feature/cashier-backend-foundation`.

**Penting:** endpoint tersebut belum dianggap tersedia di server produksi. Form transaksi tetap nonaktif sampai typecheck, tes unit/integrasi D1, tinjauan migration, dan persetujuan deployment selesai. Jangan mengaktifkan method transaksi hanya berdasarkan keberadaan method di aplikasi desktop.


## Komponen cetak struk kasir

Komponen `CashierReceiptWindow` menyediakan pratinjau dan dialog cetak struk dari objek `CashierHistoryRow` (data riwayat penjualan kasir), termasuk ID penjualan, tanggal, status, produk, tujuan, metode pembayaran, nominal, dan SN/referensi provider. Pencetakan ditolak kecuali status penjualan `success`.

Komponen ini kini dipanggil dari tombol **Cetak Struk** pada halaman riwayat kasir. Tombol hanya aktif pada baris berstatus `success`; status pending/unknown/failed tidak dapat dicetak. Integrasi UI ini masih menunggu backend kasir diuji dan diaktifkan di produksi. Jangan mengisi struk kasir dari `TransactionHistoryRow` (transaksi member); kedua jenis data berbeda.

Pengujian manual setelah integrasi:
1. Pilih penjualan kasir berstatus sukses dari riwayat kasir.
2. Pastikan semua nilai pada pratinjau cocok dengan data server.
3. Coba status pending/unknown/failed; aplikasi harus menolak pencetakan.
4. Uji printer thermal 58 mm dan 80 mm, serta printer Windows biasa.
5. Pastikan cetak ulang tidak membuat transaksi baru atau mengubah saldo.

## Keamanan autentikasi desktop

Rancangan prasyarat autentikasi native multi-komputer tersedia di [docs/DESKTOP_AUTH_SECURITY.md](docs/DESKTOP_AUTH_SECURITY.md). Header `Origin` pada client saat ini hanya kompatibilitas request, bukan identitas perangkat. Jangan gunakan aplikasi untuk transaksi produksi sampai autentikasi perangkat, pencabutan sesi, dan pengujian selesai.


### Status integrasi UI riwayat kasir (belum rilis)
- Akun kasir non-demo menampilkan menu Riwayat Penjualan Kasir yang memanggil endpoint owner-scoped `GET /api/cashier/history`.
- Filter `created/queued/pending/unknown/success/failed` hanya ditampilkan pada riwayat kasir; filter riwayat member admin tetap seperti sebelumnya.
- Tombol **Cek Status** hanya aktif untuk `queued/pending/unknown` dan memakai referensi provider yang sama. Tidak membuat order baru.
- Tombol **Cetak Struk** hanya aktif untuk status `success`.
- Endpoint backend masih di branch pengembangan. Karena itu halaman ini belum dapat dipastikan berfungsi terhadap server produksi. Belum ada build/kompilasi WPF atau uji printer setelah perubahan ini; lakukan build lokal dan uji dengan akun kasir uji setelah backend disetujui.


## Admin penjualan dan laporan kasir (kode belum dirilis)
- Halaman **Penjualan Seluruh Kasir** memakai `GET /api/cashiers/sales`, paginasi 50 baris, rentang tanggal, status, dan filter ID kasir. Data menampilkan nama/username kasir, produk, tujuan, metode pembayaran, harga, dan status.
- Halaman **Laporan Seluruh Kasir** memakai `GET /api/cashiers/reports` dan menampilkan total order, sukses, omzet sukses, laba sukses, serta ringkasan per kasir.
- Menu administrasi kini mempertimbangkan permission `cashier.reports.all`, `cashier.audit.read`, dan `cashiers.manage` selain permission admin yang sudah ada.
- Filter ID kasir menerima ID akun kasir dari server; daftar akun belum otomatis dipilih dari dropdown.
- Endpoint memerlukan backend pada branch `feature/cashier-backend-foundation`; tidak ada endpoint yang diaktifkan atau dipanggil pada produksi dalam pekerjaan ini.
- Belum dilakukan build .NET/WPF atau uji respons API. Tanggal harus menggunakan format `YYYY-MM-DD`. Jangan menganggap angka laporan tersedia sampai backend dan migration kasir lolos tes serta deployment disetujui.


## Pengelolaan akun karyawan (UI pengembangan)
- Halaman Pengguna / Kasir kini memuat daftar akun dari `GET /api/cashiers/staff`, pembuatan akun dengan password awal, perubahan nama, dan aktivasi/nonaktifkan akun melalui `PATCH /api/cashiers/staff/:id`.
- Pembuatan akun mengikuti validasi backend: username 3–40 karakter, nama 2–80 karakter, email opsional, password 12–128 karakter. Password tidak dapat dibaca kembali dari server; berikan secara aman kepada karyawan.
- Filter penjualan kini memakai daftar kasir dari API, bukan input ID manual.
- Endpoint tidak tersedia pada server produksi sampai branch backend diuji dan deployment disetujui. UI ini belum dikompilasi atau diuji terhadap API nyata.


## Audit aktivitas karyawan
- Menu Aktivitas Karyawan kini membaca hingga 100 catatan terbaru dari `GET /api/cashiers/activity`.
- Kolom menampilkan waktu, nama/username admin, tindakan, objek, ID objek, dan detail audit yang dikembalikan server.
- Endpoint dibatasi izin server `cashier.audit.read`; UI tidak membuat atau mengubah log.
- Aktivitas hanya tersedia setelah backend branch pengembangan ditinjau, diuji, dimigrasikan dan dideploy secara terpisah. Kode desktop belum dikompilasi atau diuji terhadap server nyata.


## Visibilitas menu dan pemeriksaan izin desktop

Menu administrasi desktop sekarang ditampilkan berdasarkan izin spesifik dari sesi server:
- `cashiers.manage`: akun karyawan/kasir.
- `cashier.audit.read`: aktivitas karyawan.
- `cashier.reports.all`: penjualan seluruh kasir dan laporan seluruh kasir.
- Super Admin dapat melihat seluruh menu administrasi tersebut.

Handler halaman juga memeriksa izin sebelum membuka halaman. Pemeriksaan desktop ini hanya lapisan pengalaman pengguna; backend wajib tetap memvalidasi izin pada setiap endpoint. Aplikasi tidak menyediakan editor pemberian izin/role karena perubahan role harus ditentukan oleh kebijakan dan endpoint admin server yang telah diaudit.

## Shift kasir (rancangan)

Rancangan dan source UI shift tersedia di [docs/CASHIER_SHIFT_DESIGN.md](docs/CASHIER_SHIFT_DESIGN.md). Windows kini memiliki kontrol status, buka shift, tutup shift, dan riwayat melalui API server. Halaman laporan admin juga menampilkan ringkasan selisih kas dan menyediakan rincian shift seluruh kasir. Implementasi API/migrasi berada di branch pengembangan backend [feature/cashier-backend-foundation](https://github.com/Ro0TN3T/ncpulsa-admin-panel/tree/feature/cashier-backend-foundation). Semua source masih perlu kompilasi dan uji staging; migrasi belum diterapkan dan transaksi POS tetap terkunci sampai seluruh gerbang keamanan lolos.

## Ekspor laporan kasir

Halaman **Penjualan Seluruh Kasir** memiliki aksi **Ekspor semua hasil CSV**. File menggunakan UTF-8 BOM agar karakter Indonesia terbaca di Excel, setiap kolom teks di-escape, dan nilai teks yang berpotensi menjadi formula spreadsheet dinetralkan. Ekspor mengambil seluruh halaman hasil filter tanggal/status/kasir melalui paginasi server, hingga batas aman 20.000 baris per file. Jika hasil lebih banyak, persempit filter sebelum mengekspor. Ekspor juga membatalkan proses jika total berubah selama pengambilan halaman, ada halaman kosong sebelum waktunya, atau ID transaksi kosong/duplikat; ini mencegah file parsial atau penggandaan baris. Tombol ekspor dinonaktifkan sementara selama proses berjalan untuk mencegah ekspor ganda.

Halaman **Laporan Seluruh Kasir** memiliki aksi **Cetak / Simpan PDF** melalui dialog printer Windows. Untuk membuat PDF, pilih printer **Microsoft Print to PDF** jika tersedia. Isi laporan berasal dari ringkasan server yang sedang tampil. Fitur ekspor/cetak ini hanya membaca data dan tidak mengubah transaksi.

Pengujian yang masih wajib: buka CSV di Excel/LibreOffice, periksa karakter khusus dan data yang diawali `=`, `+`, `-`, atau `@`; cetak ke PDF dan pastikan seluruh ringkasan serta rincian per kasir terbaca.

## Syarat sebelum rilis operasional

Lihat [docs/RELEASE_READINESS.md](docs/RELEASE_READINESS.md). Status saat ini masih **belum siap transaksi produksi**: backend kasir masih di branch pengembangan, migrasi belum diterapkan, endpoint belum dideploy, dan aplikasi WPF belum dibuild serta diuji pada PC Windows. Jangan mengaktifkan proses penjualan atau mengubah sistem produksi sampai seluruh gerbang rilis dipenuhi.


Rancangan autentikasi desktop berbasis device authorization tersedia di [docs/DESKTOP_AUTH_DESIGN.md](docs/DESKTOP_AUTH_DESIGN.md); belum diimplementasikan. Sampai autentikasi perangkat dan seluruh pengujian rilis selesai, transaksi kasir tetap terkunci.


## Pascabayar kasir (source pengembangan, belum aktif)
Alur pascabayar dipisahkan dari prabayar. Backend branch `feature/cashier-backend-foundation` kini memiliki migration `database/migrations/0026_cashier_postpaid.sql` dan endpoint khusus:
- `POST /api/cashier/postpaid/inquiries` menjalankan inquiry provider `inq-pasca`, menyimpan snapshot nama pelanggan, periode, tarif/daya, tagihan, biaya admin, total, dan masa berlaku, lalu membuat quote kasir.
- `POST /api/cashier/postpaid/inquiries/:id/pay` memakai quote tersimpan, reservasi penjualan, validasi tunai atau persetujuan saldo member, idempotency key, lalu mengirim command `pay-pasca`.
- `POST /api/cashier/postpaid/sales/:id/recheck` memakai referensi inquiry yang sama dengan command `status-pasca`; tidak membuat pembayaran kedua.

Windows source memiliki panel rincian pascabayar terpisah serta method API client untuk inquiry, bayar, dan cek status. Tombol inquiry dan bayar masih dinonaktifkan karena autentikasi perangkat desktop belum selesai, endpoint belum diuji staging, dan backend belum dideploy. Validasi ulang inquiry tepat sebelum pembayaran kini ditambahkan di backend branch pengembangan: command `inq-pasca` dijalankan ulang dengan referensi sama dan seluruh snapshot pelanggan/periode/tarif/tagihan/admin/total/biaya provider harus cocok; jika tidak, quote dibatalkan dan pembayaran tidak dikirim. Unit test pencocokan snapshot sudah ditulis tetapi belum dijalankan. Halaman detail/history pascabayar, autentikasi desktop, tes integrasi/concurrency/refund/shift, serta build WPF masih menjadi pekerjaan wajib. Migration belum diterapkan; Worker produksi, D1, panel web, dan APK tidak diubah.


## Audit kelengkapan fitur

Matriks fitur yang sudah ada, yang masih terkunci, dan prasyarat produksi tersedia di [docs/FEATURE_AUDIT.md](docs/FEATURE_AUDIT.md). Build Windows .NET 10 x64 juga divalidasi melalui GitHub Actions pada Pull Request dan push ke `main`.
