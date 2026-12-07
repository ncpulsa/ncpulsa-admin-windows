# Autentikasi Desktop NcPulsa — rancangan implementasi

## Tujuan

Aplikasi WPF tidak boleh menyamar sebagai browser panel dengan mengirim header `Origin: https://ncpulsa-admin-panel.pages.dev`. Header Origin bukan identitas aplikasi. Aplikasi desktop juga tidak boleh menyimpan shared secret permanen yang sama di setiap salinan EXE.

## Alur yang direkomendasikan: OAuth 2.0 Device Authorization

1. Desktop meminta device authorization ke endpoint khusus. Server membuat `device_code` acak berentropi tinggi, `user_code` singkat untuk ditampilkan, URL verifikasi, interval polling, dan waktu kedaluwarsa (contoh 5 menit).
2. Pengguna membuka URL verifikasi di browser yang sudah login ke panel web NcPulsa, memasukkan user code, lalu melihat nama aplikasi, device label, waktu, dan akun admin yang akan memberi izin.
3. Pengguna menyetujui atau menolak. Persetujuan harus memakai sesi web yang sah dan proteksi CSRF web yang tetap berlaku.
4. Desktop melakukan polling dengan device_code sesuai interval. Server hanya menerbitkan token setelah persetujuan. Kode yang kedaluwarsa, ditolak, salah, atau telah dipakai tidak boleh diterbitkan ulang.
5. Server menerbitkan access token berumur pendek dan refresh token yang dapat dirotasi. Refresh token disimpan di Windows Credential Manager/DPAPI; access token hanya di memori. Jangan simpan password admin atau token member.
6. Setiap request desktop memakai `Authorization: Bearer` dan header identifikasi protokol desktop. Otorisasi tetap dilakukan di server berdasarkan akun, status perangkat, masa berlaku token, dan permission terbaru.
7. Admin dapat melihat daftar perangkat aktif, waktu terakhir digunakan, label perangkat, serta mencabut satu perangkat. Pencabutan harus segera menolak access/refresh token berikutnya; access token perlu introspeksi/revocation check atau masa berlaku sangat pendek.
8. Logout mencabut refresh token di server, menghapus kredensial lokal, dan mengosongkan token memori.

## Penyimpanan server

Tabel khusus, misalnya `admin_desktop_devices`, menyimpan:
- device ID acak, admin ID pemilik, label perangkat, status pending/approved/revoked;
- hash device_code/user_code dan waktu kedaluwarsanya;
- hash refresh token aktif, token family/rotation counter, waktu kedaluwarsa;
- created_at, approved_at, last_seen_at, revoked_at, serta metadata audit minimal.

Simpan hash token, bukan token mentah. Gunakan indeks unik untuk kode/token hash dan transaksi atomik untuk approval, polling, rotasi, dan pencabutan. Batasi percobaan user_code dan polling per IP/perangkat. Jangan mencatat token atau kode rahasia di log.

## Pemisahan CSRF dan autentikasi

- Request web berbasis cookie tetap wajib memiliki Origin yang diizinkan dan proteksi CSRF yang berlaku sekarang.
- Request desktop memakai bearer token khusus perangkat; jangan memakai cookie sesi web dan jangan memalsukan Origin panel.
- Endpoint device authorization/token hanya menerima metode dan content type yang ditentukan, validasi input ketat, rate limit, dan respons no-store.
- Bearer token tidak boleh otomatis membuka endpoint member atau menggantikan persetujuan wallet member.
- Permission diperiksa pada setiap endpoint; token perangkat tidak boleh membawa permission statis yang mengabaikan perubahan role admin.

## Gerbang sebelum implementasi dan aktivasi

- Review threat model dan skema token; pastikan tidak ada shared secret di EXE.
- Implementasikan migration terpisah dan endpoint device authorization/token/revoke di branch pengembangan.
- Uji approval satu kali, code brute force, expiry, replay, refresh rotation/reuse detection, multi-device, revoke, perubahan role/permission, dan logout.
- Pastikan semua route admin desktop yang memerlukan bearer auth tetap menggunakan permission middleware yang sama.
- Jangan mengaktifkan transaksi POS atau menerapkan migration ke D1 produksi sebelum review keamanan dan persetujuan eksplisit.

## Status

Dokumen desain saja. Belum ada endpoint, tabel, atau perubahan autentikasi produksi. Windows client saat ini masih memakai login admin berbasis cookie dan header Origin kompatibilitas; karena itu transaksi POS tetap dikunci.
