# Uji Coba NcPulsa Admin Windows

## Mode Demo lokal

1. Jalankan aplikasi.
2. Pada layar masuk, pilih **Buka Mode Demo (Tanpa Server)**.
3. Jelajahi beranda kasir dan menu Transaksi Baru.
4. Pilih Tunai atau Saldo Member untuk memeriksa pergantian panel pembayaran.
5. Gunakan tombol Keluar untuk kembali ke layar masuk.

Mode Demo menggunakan sesi simulasi lokal. Mode ini tidak mengirim HTTP request, tidak login ke akun produksi, tidak membaca data member/produk, tidak memotong saldo, dan tidak mengirim transaksi provider. Kontrol transaksi yang memerlukan backend tetap nonaktif.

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

## Batas uji coba

- Mode Demo hanya menguji tampilan dan navigasi, bukan transaksi nyata.
- Login server adalah jalur terpisah dan tetap memakai API yang ada. Jangan gunakan untuk uji transaksi kasir.
- Endpoint transaksi kasir belum siap untuk penggunaan operasional.
- Jangan jalankan migrasi database atau deploy Worker dari repository backend selama uji tampilan ini.
