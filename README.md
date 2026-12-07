# NcPulsa Admin Windows

Aplikasi desktop **native Windows** untuk operasional loket NcPulsa dan administrasi karyawan.

## Teknologi
- C# dan WPF (kontrol desktop Windows asli).
- Tidak menggunakan WebView atau Electron.
- Setiap komputer menjadi client yang terhubung ke backend pusat.
- Build dan packaging dilakukan lokal di Windows; GitHub Actions tidak diperlukan.

## Hak akses
- **Admin utama:** akses administrasi penuh.
- **Kasir:** transaksi yang diizinkan, cetak struk, dan riwayat transaksi miliknya.
- Kasir tidak boleh mengakses pengaturan harga, kredensial provider, pengelolaan member, atau konfigurasi server.
- Pemeriksaan hak akses wajib dilakukan di server, bukan hanya menyembunyikan menu di aplikasi.

## Modul yang direncanakan
1. Login.
2. Dashboard dan transaksi baru.
3. Pulsa dan paket data/SMS.
4. Token PLN dan PLN pascabayar.
5. Pembayaran lain.
6. Hasil transaksi dan cetak struk.
7. Riwayat transaksi kasir.
8. Pengguna/kasir, aktivitas, dan laporan seluruh kasir untuk admin.

## Keamanan dan batas perubahan
Repo ini terpisah dari panel web NcPulsa, aplikasi Android, Cloudflare Worker, dan D1 produksi. Jangan mengubah sistem produksi atau menjalankan migrasi tanpa persetujuan eksplisit dan rencana kompatibilitas. Sebelum integrasi, audit endpoint API, autentikasi, format request/response, dan skema yang sudah ada.

## Target
- Windows 10 dan versi lebih baru yang didukung runtime .NET.
- Target framework proyek: .NET 10 WPF.
- EXE/installer dibuat dari PC Windows secara lokal.
