# Build dan Uji Login NcPulsa Admin Windows

## Perilaku aplikasi

Aplikasi langsung menampilkan layar login server NcPulsa. Tidak ada Mode Demo, akun simulasi, atau sesi lokal. Gunakan akun admin/kasir yang memang terdaftar di server. Koneksi internet diperlukan.

1. Jalankan aplikasi.
2. Masukkan username/email dan password akun yang terdaftar.
3. Tekan **Masuk ke Server**.
4. Pastikan akun yang berhasil masuk hanya melihat menu sesuai permission yang dikirim server.
5. Uji logout/tutup aplikasi dan pastikan sesi lokal tidak ditinggalkan di disk.

Jika login gagal, periksa pesan dari server dan koneksi internet. Jangan membuat akun palsu atau menganggap tampilan halaman sebagai bukti bahwa endpoint POS sudah tersedia.

## Build EXE di Windows 10/11

Persyaratan:
- Windows x64.
- .NET 10 SDK (bukan hanya .NET Runtime).
- PowerShell.

Dari folder hasil clone repository, jalankan:

```powershell
Set-ExecutionPolicy -Scope Process Bypass
.\build-release.ps1
```

File hasil publish berada di:

```text
artifacts\win-x64\NcPulsa.Admin.Windows.exe
```

Build memakai self-contained single-file untuk Windows x64, sehingga komputer uji tidak perlu memasang .NET Runtime terpisah. Build harus dilakukan pada Windows; repository ini tidak memakai GitHub Actions.

## Batas penggunaan produksi

- Penghapusan Mode Demo hanya menghilangkan jalur simulasi lokal; bukan implementasi autentikasi perangkat.
- Client masih menggunakan sesi cookie dan header Origin kompatibilitas. Header Origin bukan identitas perangkat.
- Endpoint POS kasir, migrasi, device authorization, dan pencabutan perangkat belum dinyatakan siap produksi.
- Form transaksi kasir tetap terkunci sampai backend, keamanan, staging, dan pengujian disetujui.
- Jangan menjalankan migrasi database atau deploy Worker dari repository backend sebagai bagian build desktop ini.
