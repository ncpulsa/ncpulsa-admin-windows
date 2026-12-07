# Rancangan Shift Kasir NcPulsa

Status: source UI Windows dan API backend pengembangan sudah ditambahkan. Belum dikompilasi, diuji end-to-end, atau diaktifkan di server.

## Tujuan

Mencatat pergantian tanggung jawab kasir secara terpusat untuk beberapa komputer. Data shift tidak boleh disimpan hanya di file lokal atau memori aplikasi karena transaksi dari beberapa PC harus masuk ke saldo kas dan laporan yang sama.

## Alur kasir

1. Kasir login dan server memverifikasi akun serta permission.
2. Kasir memilih Buka Shift, memasukkan modal awal tunai (rupiah bulat, bilangan bulat non-negatif).
3. Server membuat satu shift aktif untuk kasir dan loket yang ditetapkan. Server menolak pembukaan shift kedua yang tumpang tindih.
4. Setiap penjualan POS baru wajib dikaitkan dengan shift aktif yang dimiliki kasir. ID shift tidak boleh diterima begitu saja dari input klien tanpa pemeriksaan kepemilikan/status.
5. Penjualan tunai sukses menambah kas yang diharapkan. Pembayaran saldo member tidak menambah kas tunai.
6. Transaksi pending/unknown tidak dihitung sebagai kas final sampai status terminal dipastikan.
7. Kasir memilih Tutup Shift, mengisi uang tunai hasil hitung. Server menghitung kas yang diharapkan dan selisih dari transaksi tunai sukses, pengembalian tunai yang tervalidasi, dan modal awal.
8. Shift yang ditutup menjadi read-only. Koreksi hanya melalui proses admin dengan audit log, bukan mengedit angka shift secara langsung.

## Kontrak API yang direncanakan

- GET /api/cashier/shifts/current: membaca shift aktif milik kasir yang login.
- POST /api/cashier/shifts/open: membuka shift dengan modal awal dan identitas loket yang diizinkan.
- POST /api/cashier/shifts/:id/close: menutup shift dengan jumlah kas hasil hitung.
- GET /api/cashier/shifts/history: riwayat shift milik kasir.
- GET /api/cashiers/shifts: rincian shift seluruh kasir untuk admin dengan permission laporan.
- Admin: endpoint terpisah untuk melihat seluruh shift dan rekonsiliasi; permission khusus harus diperiksa server-side.

## Aturan keamanan dan konsistensi

- Satu shift aktif per kasir/loket sesuai kebijakan yang ditetapkan server; gunakan constraint database, bukan pemeriksaan UI saja.
- Semua nilai uang berupa integer rupiah yang aman; tolak pecahan, negatif, NaN, dan overflow.
- Shift hanya dapat dibuka/ditutup oleh pemiliknya atau admin dengan permission khusus.
- Penjualan tidak boleh commit tanpa shift aktif yang valid.
- shift_id pada penjualan diisi dan diverifikasi server; klien tidak dapat memindahkan transaksi ke shift kasir lain.
- Tutup shift harus atomik terhadap perubahan status dan penghitungan saldo kas; request berulang harus idempotent.
- Transaksi pending/unknown tidak boleh dipaksa menjadi sukses/gagal untuk menyesuaikan kas.
- Refund tunai harus tercatat sebagai arus kas keluar satu kali; refund saldo member tidak mengubah kas tunai.
- Semua buka/tutup/koreksi dicatat ke audit log.
- Tidak menyimpan modal awal atau hasil hitung hanya di PC, agar beberapa komputer memiliki sumber data yang sama.

## Status dan syarat rilis

- Migration draft `database/migrations/0025_cashier_shifts.sql` sudah dibuat pada branch backend pengembangan; belum dijalankan pada database mana pun.
- API buka/tutup/current/history dan rincian admin sudah ditambahkan pada branch backend pengembangan.
- Windows memiliki kontrol buka/tutup shift, status aktif, histori shift, ringkasan admin, dan rincian seluruh kasir.
- Regression test SQLite sudah ditulis untuk batas satu shift aktif, perhitungan kas, penutupan idempotent, dan penolakan tutup saat transaksi belum final; belum dijalankan pada full repository fixture atau D1.
- Wajib kompilasi TypeScript dan WPF, lalu uji dua akun kasir pada dua PC staging, dua permintaan buka bersamaan, status pending/unknown, close idempotency, dan selisih kas.
- Jangan mengaktifkan transaksi POS di produksi sampai desktop authentication dan seluruh gerbang rilis disetujui.

## Belum termasuk

Pengelolaan banyak cabang/loket, transfer modal antar kasir, dan koreksi kas oleh supervisor memerlukan kebijakan bisnis serta permission tambahan. Jangan menganggap fitur tersebut otomatis tersedia hanya karena rancangan shift ada.
