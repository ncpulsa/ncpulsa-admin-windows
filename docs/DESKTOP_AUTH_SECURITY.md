# Rancangan Keamanan Autentikasi Desktop NcPulsa

## Status

Dokumen desain dan prasyarat implementasi. Ini bukan perubahan autentikasi backend dan tidak mengaktifkan transaksi kasir.

## Temuan saat ini

Client WPF memakai endpoint HTTPS Worker, menyimpan cookie sesi di CookieContainer dalam memori proses, dan mengirim header Origin panel web agar kompatibel dengan guard request Worker saat ini.

Header Origin tersebut **bukan identitas aplikasi atau perangkat**. Aplikasi desktop dapat menuliskannya sendiri. Karena itu, Origin allow-list hanya boleh menjadi pemeriksaan asal browser, bukan dasar pemberian hak kasir atau kepercayaan perangkat.

Cookie sesi yang hanya berada di memori mengurangi risiko tertinggal di disk, tetapi belum cukup untuk pengelolaan banyak komputer: belum ada identitas perangkat, daftar sesi per perangkat, atau pencabutan satu perangkat yang hilang.

## Sasaran keamanan sebelum dipakai karyawan

1. **Autentikasi pengguna tetap di server.** Setiap karyawan memiliki akun sendiri; jangan menyimpan password setelah login dan jangan membuat akun kasir bersama.
2. **Identitas perangkat terdaftar.** Backend menerbitkan identitas perangkat setelah proses enrollment admin yang eksplisit. Jangan menanam satu API key rahasia yang sama ke semua EXE.
3. **Token berumur pendek.** Gunakan access token berumur pendek dan refresh token yang dirotasi, disimpan dengan perlindungan Windows DPAPI/Credential Manager. Refresh token harus terikat pada sesi/perangkat dan dapat dicabut server-side.
4. **Pencabutan sesi/perangkat.** Admin dapat melihat sesi/perangkat aktif, mencabut perangkat hilang, dan memaksa login ulang. Logout mencabut refresh token, bukan hanya menghapus cookie lokal.
5. **Permission server-side.** Setiap endpoint memeriksa permission dan identitas kasir dari sesi terautentikasi. ID kasir dari body/query tidak boleh menentukan pemilik transaksi.
6. **Perlindungan transaksi.** Pertahankan quote yang memiliki masa berlaku, otorisasi member satu kali, idempotency key, dan aturan bahwa status queued/pending/unknown hanya boleh diperiksa ulang—bukan membuat order provider baru.
7. **Transport.** HTTPS wajib. Jangan menerima sertifikat tidak valid, jangan menonaktifkan validasi TLS, dan jangan mengirim kredensial/token ke host hasil redirect.
8. **Audit.** Catat login, logout, enrollment, pencabutan perangkat, perubahan hak akses, dan transaksi; jangan mencatat password, token, atau rahasia provider.

## Urutan implementasi yang aman

### Tahap A — backend (belum dikerjakan)

- Rancang tabel sesi/perangkat desktop terpisah dari sesi browser yang sudah berjalan.
- Tambahkan endpoint enrollment, refresh, logout/revoke, dan daftar/revoke perangkat.
- Access token berumur pendek; refresh token acak berentropi tinggi, hash di D1, rotasi atomik, deteksi pemakaian ulang.
- Kaitkan perangkat ke admin/kasir, status aktif, waktu terakhir terlihat, dan metadata minimum.
- Tambahkan rate limit login/enrollment/refresh dan audit log.
- Pastikan route lama panel web dan Android tidak berubah.

### Tahap B — client WPF (belum dikerjakan)

- Enrollment hanya dengan persetujuan admin.
- Simpan refresh token menggunakan Windows DPAPI/Credential Manager; jangan simpan password.
- Simpan access token hanya di memori.
- Saat refresh gagal/reuse terdeteksi/perangkat dicabut, hapus kredensial lokal dan minta login ulang.
- Jangan menganggap header Origin sebagai autentikasi.
- Sediakan logout dan tampilan status perangkat/sesi.

### Tahap C — pengujian sebelum rilis

- Uji dua komputer dengan akun kasir berbeda.
- Uji kasir tidak dapat mengakses laporan global atau pengelolaan karyawan.
- Uji pencabutan perangkat saat sesi masih aktif.
- Uji refresh token rotation, replay, expiry, dan logout.
- Uji redirect lintas host tidak membawa cookie/token.
- Uji bahwa panel web, APK, Worker produksi, D1, dan alur Digiflazz yang sudah ada tetap tidak berubah.

## Larangan sementara

- Jangan menambahkan secret statis ke EXE.
- Jangan menganggap Origin spoofable sebagai bukti identitas desktop.
- Jangan memakai cookie sesi admin browser sebagai solusi final multi-PC.
- Jangan migrasi atau deploy perubahan autentikasi ke produksi sebelum tes dan persetujuan eksplisit.
- Jangan mengaktifkan tombol transaksi Windows sebelum kontrak autentikasi dan backend kasir lulus pengujian.

## Keputusan

Aplikasi desktop boleh terus dikembangkan dalam mode demo dan lapisan API nonaktif. Integrasi kasir produksi menunggu implementasi Tahap A–C.