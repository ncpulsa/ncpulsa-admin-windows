# NcPulsa Admin Windows — Release Readiness

Dokumen ini mencegah aplikasi desktop dipakai untuk transaksi nyata sebelum seluruh komponen dan alur keamanannya terbukti.

## Status saat ini

Mode Demo lokal sudah dihapus dari layar login dan jalur internal jendela utama. Aplikasi hanya menyediakan login server; ini tidak sama dengan autentikasi perangkat desktop.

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
- **Penghambat keamanan yang masih terbuka:** desktop saat ini mengirim header `Origin` web panel untuk kompatibilitas Worker. Header `Origin` yang ditulis aplikasi desktop bukan bukti identitas perangkat dan tidak boleh dipakai sebagai autentikasi.
- Spesifikasi alur pascabayar tersedia di [docs/POSTPAID_CASHIER_FLOW.md](POSTPAID_CASHIER_FLOW.md). Backend branch pengembangan kini memiliki migration `0026_cashier_postpaid.sql` dan endpoint khusus inquiry `inq-pasca`, pembayaran `pay-pasca`, serta cek status `status-pasca`; Windows memiliki panel rincian pascabayar dan method API client. Belum ada device auth, tombol inquiry/pembayaran masih dikunci, dan tes integrasi belum dijalankan.
- Tidak ada transaksi produksi atau perubahan pada Worker, D1, panel web, maupun APK sebagai bagian pekerjaan ini.

## Gerbang wajib sebelum rilis

### A. Build desktop
- [ ] Pastikan source tidak menyediakan jalur Mode Demo, akun simulasi, atau sesi lokal.
- [ ] Jalankan `Set-ExecutionPolicy -Scope Process Bypass -Force` bila PowerShell memblokir script.
- [ ] Pastikan workflow GitHub Actions **Windows Desktop Build** sukses.
- [ ] Jalankan `./build-release.ps1` pada Windows dengan .NET 10 SDK.
- [ ] Pastikan proses restore dan publish selesai tanpa error.
- [ ] Jalankan EXE pada Windows 10/11 x64.
- [ ] Uji login server dengan akun admin dan kasir uji; pastikan role dan permission membatasi menu dengan benar.
- [ ] Uji skala layar, resolusi, dan ukuran font pada beberapa PC.
- [ ] Uji printer thermal 58 mm, 80 mm, dan printer Windows standar.
- [ ] Uji ekspor CSV pada Excel/LibreOffice, termasuk teks berawalan formula dan karakter khusus.
- [ ] Uji ekspor saat data berubah bersamaan.
- [ ] Uji cetak laporan ke Microsoft Print to PDF dan printer fisik.
- [ ] Uji cetak ulang struk dari riwayat kasir dan daftar penjualan admin; hanya status sukses yang boleh dicetak.

### B. Autentikasi dan otorisasi
- [ ] Implementasikan autentikasi desktop/perangkat yang diverifikasi server, tanpa shared secret permanen di EXE.
- [ ] Uji login, logout, kedaluwarsa sesi, pencabutan sesi, dan pemulihan koneksi.
- [ ] Pastikan endpoint server memeriksa permission pada setiap request.
- [ ] Uji akun tanpa izin dan isolasi data antar kasir.
- [ ] Jangan menyimpan password member, token rahasia provider, atau secret server pada komputer kasir.

### C. Backend dan database POS
- [ ] Jalankan TypeScript typecheck, lint, dan seluruh unit test.
- [ ] Jalankan integration test dengan D1 lokal/test database, termasuk migrasi berurutan.
- [ ] Uji concurrency/idempotency untuk quote, reservasi, commit, dan retry.
- [ ] Uji timeout provider dan status pending/unknown; tidak boleh membuat order kedua.
- [ ] Uji refund satu kali hanya setelah status gagal dipastikan.
- [ ] Uji otorisasi wallet member: token sekali pakai, terikat ke quote dan nominal.
- [ ] Cocokkan seluruh field request/response endpoint dengan DTO desktop.
- [ ] Verifikasi aturan cek status provider dan rate limit terhadap dokumentasi Digiflazz terkini.

### D. Uji alur bisnis prabayar, pascabayar, dan shift
- [ ] Uji penjualan tunai prabayar: uang diterima, kembalian, struk, dan rekonsiliasi.
- [ ] Uji alur shift end-to-end; transaksi harus terikat ke shift aktif.
- [ ] Uji pembayaran saldo member dengan persetujuan member dari perangkat member.
- [x] Source endpoint inquiry pascabayar khusus dengan command provider `inq-pasca` ditambahkan di branch pengembangan (belum dideploy).
- [x] Simpan snapshot inquiry di server; jangan percaya nominal/nama/SKU yang dikirim desktop.
- [ ] Tampilkan nama pelanggan, nomor pelanggan, periode, tarif/daya, tagihan, admin, total, dan masa berlaku sesuai data provider.
- [ ] Wajibkan konfirmasi kasir setelah rincian tagihan tampil.
- [x] Tambahkan validasi ulang `inq-pasca` sebelum reservasi/debit; semua bidang snapshot harus cocok dan quote dibatalkan bila berubah atau provider tidak pasti. Unit test snapshot ditulis, belum dijalankan. [ ] Uji integrasi `pay-pasca` dan idempotency.
- [ ] Jalankan unit test dan uji integrasi untuk perubahan nominal/identitas, inquiry kedaluwarsa, pembayaran ganda, dan retry jaringan.
- [x] Source endpoint cek status pascabayar `status-pasca` menggunakan referensi inquiry yang sama ditambahkan (belum diuji integrasi).
- [ ] Pastikan status pending/unknown memblokir tutup shift sampai direkonsiliasi.
- [ ] Cetak struk pascabayar hanya setelah sukses dipastikan.
- [ ] Uji transaksi sukses, gagal, pending, unknown, dan gangguan jaringan.
- [ ] Pastikan kasir hanya melihat riwayat miliknya; admin sesuai permission melihat seluruh kasir.

### E. Rilis dan operasi
- [ ] Review migration dan perubahan Worker secara terpisah.
- [ ] Backup dan rencana rollback tersedia.
- [ ] Uji di environment staging terlebih dahulu.
- [ ] Minta persetujuan eksplisit sebelum migration atau deployment produksi.
- [ ] Rilis desktop bertahap ke satu PC uji sebelum beberapa komputer.
- [ ] Pantau error, audit log, dan rekonsiliasi sebelum memperluas penggunaan.

## Prinsip keselamatan

Jangan membuka kunci transaksi hanya karena UI selesai atau endpoint sudah ditulis. Aktivasi memerlukan hasil build, tes, review keamanan, kecocokan kontrak API, staging, dan persetujuan deployment. Perubahan desktop tidak boleh mengubah alur panel web, APK, member, atau transaksi produksi yang sudah berjalan.
