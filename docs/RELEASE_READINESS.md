# NcPulsa Admin Windows — Release Readiness

Dokumen ini mencegah aplikasi desktop dipakai untuk transaksi nyata sebelum seluruh komponen dan alur keamanannya terbukti.

## Status saat ini

**Belum siap produksi / transaksi nyata.**

- Aplikasi WPF dan halaman administrasi sudah memiliki source code untuk dashboard, riwayat, kasir, akun kasir, aktivitas, penjualan, dan laporan.
- Form transaksi dan tombol commit masih nonaktif.
- Backend POS berada di branch pengembangan `feature/cashier-backend-foundation`.
- Migration cashier belum diterapkan ke D1 produksi.
- Worker belum dideploy dengan endpoint POS.
- Source WPF belum dikompilasi setelah rangkaian perubahan terakhir.
- Ekspor CSV halaman penjualan kasir dan cetak laporan melalui printer Windows (termasuk Microsoft Print to PDF) sudah ditambahkan; keduanya belum diuji pada PC Windows.
- Login desktop sekarang menolak respons identitas yang tidak lengkap; cookie sesi tetap hanya disimpan dalam memori dan HTTP redirect otomatis dinonaktifkan.
- HTTP client/sesi desktop dibuang ketika jendela utama ditutup, termasuk penutupan biasa; kolom password dibersihkan setelah login gagal.
- **Penghambat keamanan yang masih terbuka:** desktop saat ini mengirim header `Origin` web panel untuk kompatibilitas Worker. Header `Origin` yang ditulis aplikasi desktop bukan bukti identitas perangkat dan tidak boleh dipakai sebagai autentikasi. Sebelum desktop boleh melakukan operasi tulis/penjualan, sediakan autentikasi desktop yang diverifikasi server dan pisahkan dari mekanisme proteksi CSRF web.
- Tidak ada transaksi produksi atau perubahan pada Worker, D1, panel web, maupun APK sebagai bagian pekerjaan ini.

## Gerbang wajib sebelum rilis

### A. Build desktop
- [ ] Jalankan `Set-ExecutionPolicy -Scope Process Bypass -Force` bila PowerShell memblokir script.
- [ ] Jalankan `./build-release.ps1` pada Windows dengan .NET 10 SDK.
- [ ] Pastikan proses restore dan publish selesai tanpa error.
- [ ] Jalankan EXE pada Windows 10/11 x64.
- [ ] Uji mode demo dan navigasi semua halaman.
- [ ] Uji skala layar, resolusi, dan ukuran font pada beberapa PC.
- [ ] Uji printer thermal 58 mm, 80 mm, dan printer Windows standar.
- [ ] Uji ekspor CSV pada Excel/LibreOffice, termasuk teks berawalan formula dan karakter khusus.
- [ ] Uji ekspor saat data berubah bersamaan: aplikasi harus membatalkan ekspor jika total berubah, halaman kosong sebelum waktunya, atau ID transaksi duplikat; tidak boleh membuat CSV parsial.
- [ ] Uji cetak laporan ke Microsoft Print to PDF dan printer fisik; pastikan seluruh halaman terbaca.

### B. Autentikasi dan otorisasi
- [ ] Hapus ketergantungan autentikasi/otorisasi pada header `Origin` yang dapat dibuat oleh klien desktop; pertahankan proteksi CSRF web tanpa mengubah alur web yang berjalan.
- [x] Rancangan autentikasi desktop/perangkat berbasis OAuth Device Authorization tersedia di [docs/DESKTOP_AUTH_DESIGN.md](DESKTOP_AUTH_DESIGN.md); belum diimplementasikan.
- [ ] Implementasikan autentikasi desktop/perangkat yang diverifikasi server (tanpa shared secret permanen di EXE), dengan sesi berumur terbatas, pencabutan perangkat, dan rotasi kredensial.
- [ ] Uji respons login malformed/tidak lengkap: aplikasi wajib menolak dan tidak membuka dashboard.
- [ ] Pastikan redirect HTTP ditolak agar cookie sesi tidak diteruskan ke host lain.
- [ ] Uji login, logout, kedaluwarsa sesi, pencabutan sesi, dan pemulihan koneksi.
- [ ] Pastikan endpoint server memeriksa permission pada setiap request.
- [ ] Uji akun tanpa izin: endpoint harus menolak meskipun request dikirim manual.
- [ ] Uji akun kasir tidak dapat membuka data admin, data kasir lain, pengaturan harga, atau kredensial provider.
- [ ] Jangan menyimpan password member, token rahasia provider, atau secret server pada komputer kasir.

### C. Backend dan database POS
- [ ] Jalankan TypeScript typecheck, lint, dan seluruh unit test.
- [ ] Jalankan integration test dengan D1 lokal/test database, termasuk migrasi berurutan.
- [ ] Uji concurrency/idempotency untuk quote, reservasi, commit, dan retry.
- [ ] Uji timeout provider dan status pending/unknown; tidak boleh membuat order kedua.
- [ ] Uji refund satu kali hanya setelah status gagal dipastikan.
- [ ] Uji otorisasi wallet member: token sekali pakai, terikat ke quote dan nominal, memiliki masa berlaku, dan tidak dapat digunakan ulang.
- [ ] Pastikan transaksi POS tetap terpisah dari transaksi member.
- [ ] Cocokkan nama field request/response setiap endpoint dengan DTO aplikasi desktop.
- [ ] Verifikasi aturan cek status provider dan rate limit terhadap dokumentasi Digiflazz terkini.

### D. Uji alur bisnis
- [ ] Uji penjualan tunai: uang diterima, kembalian, struk, dan rekonsiliasi.
- [x] Source UI buka shift, modal awal, tutup shift, selisih kas, dan histori shift sudah ditambahkan; belum dikompilasi/diuji dan memerlukan backend branch.
- [ ] Uji alur shift end-to-end pada staging: dua PC/kasir, dua permintaan buka bersamaan, penjualan lintas status, tutup shift idempotent, dan selisih kas.
- [ ] Uji laporan admin: ringkasan shift, daftar rincian shift seluruh kasir, filter tanggal, dan cetak PDF.
- [ ] Pastikan commit penjualan menolak kasir tanpa shift aktif dan mengikat penjualan ke shift pemilik.
- [ ] Uji pembayaran saldo member dengan persetujuan member dari perangkat member.
- [ ] Uji transaksi sukses, gagal, pending, unknown, dan gangguan jaringan.
- [ ] Uji resume hanya untuk reservasi yang aman dan belum pernah dikirim.
- [ ] Pastikan cetak struk hanya untuk transaksi sukses.
- [ ] Pastikan kasir hanya melihat riwayat miliknya.
- [ ] Pastikan admin melihat penjualan, laporan, dan aktivitas seluruh kasir sesuai permission.

### E. Rilis dan operasi
- [ ] Review migration dan perubahan Worker secara terpisah.
- [ ] Backup dan rencana rollback tersedia.
- [ ] Uji di environment staging terlebih dahulu.
- [ ] Minta persetujuan eksplisit sebelum migration atau deployment produksi.
- [ ] Rilis desktop bertahap ke satu PC uji sebelum beberapa komputer.
- [ ] Pantau error, audit log, dan rekonsiliasi sebelum memperluas penggunaan.

## Prinsip keselamatan

Jangan membuka kunci transaksi hanya karena UI selesai atau endpoint sudah ditulis. Aktivasi memerlukan hasil build, tes, review keamanan, kecocokan kontrak API, staging, dan persetujuan deployment. Perubahan desktop tidak boleh mengubah alur panel web, APK, member, atau transaksi produksi yang sudah berjalan.
