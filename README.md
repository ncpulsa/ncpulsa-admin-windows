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
