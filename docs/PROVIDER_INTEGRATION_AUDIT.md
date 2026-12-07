# Audit Integrasi Provider untuk Kasir Desktop

Status: READ-ONLY AUDIT — berdasarkan source `Ro0TN3T/ncpulsa-admin-panel` yang diperiksa pada 7 Desember 2026. Tidak ada source produksi yang diubah.

## Temuan penting dari source saat ini

### Pembelian prabayar member

File utama: `backend/src/member.ts`.

Alur yang berjalan sekarang:
1. Autentikasi member.
2. `memberQuote(db, userId, productId)` mengambil produk aktif, kategori aktif, provider aktif, level member, dan kemungkinan harga khusus `user_prices`.
3. Server mengambil kredensial Digiflazz melalui `getDigiflazzCredentials`.
4. Server membuat ID transaksi dan melakukan D1 batch untuk:
   - mengurangi saldo wallet dengan kondisi saldo mencukupi,
   - mengalokasikan nomor dari `transaction_sequences`,
   - membuat baris `transactions` dengan `user_id` wajib,
   - membuat `wallet_ledger` debit.
5. Server membaca `provider_ref` yang dialokasikan dan memanggil `requestDigiflazzPrepaid(...)`.
6. Respons provider dicatat melalui `logDigiflazzRequest`; hasil final diselesaikan lewat `settleTransaction`. Status belum pasti dibiarkan pending untuk rekonsiliasi.

### Mengapa alur tersebut tidak boleh dipanggil langsung oleh aplikasi kasir

- Endpoint member mensyaratkan sesi member dan mengikat transaksi ke `user_id`.
- Harga dihitung dengan aturan harga member: level dan `user_prices`. Harga loket harus memiliki aturan harga sendiri yang disepakati.
- D1 batch debit wallet adalah bagian dari reservasi pembelian member. Penjualan tunai tidak boleh menjalankan operasi ini.
- `transactions.user_id` wajib terisi dan query admin saat ini join ke tabel `users`; transaksi kasir tunai tidak bisa dimodelkan dengan nilai user palsu.
- Meniru hanya pemanggilan provider tanpa mekanisme reservasi, idempotency, settlement, dan recheck akan menimbulkan risiko order ganda atau status uang/provider tidak sinkron.

## Arsitektur yang direkomendasikan

Pisahkan tiga tanggung jawab, jangan menyalin seluruh endpoint member:

1. **Quote/pricing service**
   - Member tetap memakai `memberQuote` yang ada.
   - Kasir mendapat `cashierQuote` terpisah berdasarkan harga loket.
   - Keduanya menghasilkan objek quote tervalidasi: produk, SKU, modal, harga jual, tujuan, jenis produk, dan masa berlaku.
   - Harga selalu dihitung ulang di server saat penjualan dibuat.

2. **Provider adapter**
   - Gunakan fungsi provider yang sudah ada di `digiflazz-service.ts`: `requestDigiflazzPrepaid`, `requestDigiflazzPostpaid`, inquiry, parser, dan logging yang sesuai.
   - Buat lapisan adapter internal yang menerima konteks transaksi terverifikasi dan ID provider unik.
   - Jangan biarkan adapter mengelola wallet atau metode pembayaran.
   - Jangan mengubah perilaku pemanggil member yang sekarang. Integrasi kasir harus melalui pemanggil baru dan diuji terpisah.
   - Prabayar, inquiry pascabayar, pembayaran pascabayar, dan cek status harus mempertahankan alur provider masing-masing.

3. **Settlement/payment service**
   - Memproses ledger pembayaran berdasarkan metode: kas tunai atau wallet member.
   - Mencatat sale kasir dan actor kasir.
   - Mengelola idempotency, status, refund, dan event audit.
   - Memanggil provider adapter hanya setelah syarat pembayaran dan transaksi terpenuhi.
   - Menautkan referensi provider agar recheck memakai ID/ref awal, tidak membuat order baru.

## Keputusan implementasi yang belum boleh ditebak

1. **Harga loket:** apakah mengikuti harga jual umum di produk atau punya markup kasir tersendiri? Jangan memakai harga level member secara otomatis.
2. **Sumber data produk:** produk prabayar dapat memakai katalog yang ada; produk pascabayar harus melalui inquiry dan validasi nominal/biaya admin.
3. **Status kas:** tetapkan apakah transaksi tunai dicatat sebagai uang diterima sebelum provider dipanggil. Jika provider gagal, refund harus menjadi event terpisah.
4. **Saldo member:** challenge persetujuan harus terikat ke produk, tujuan, nominal, kasir, dan masa berlaku. Password member tidak boleh diminta.
5. **Pascabayar:** inquiry dan pembayaran harus punya state machine sendiri; jangan disamakan dengan prabayar.
6. **Rekonsiliasi:** gunakan mekanisme recheck yang ada atau adaptasi aman yang memeriksa referensi awal. Timeout bukan izin untuk mengirim ulang pembelian.
7. **Laporan:** dashboard lama membaca tabel `transactions`. Laporan kasir harus menggabungkan sumber dengan jelas tanpa menghitung transaksi dua kali.

## Tahapan implementasi yang aman

- Tahap A: buat unit/service provider adapter tanpa route publik dan tanpa efek samping otomatis saat startup.
- Tahap B: buat route kasir di branch pengembangan, permission eksplisit, serta tabel baru dengan migrasi additive.
- Tahap C: uji D1 lokal/staging dengan provider mock (tidak mengirim transaksi sungguhan).
- Tahap D: uji seluruh status pending/success/failed, timeout, duplikasi request, refund, race condition dua kasir, dan audit.
- Tahap E: review source diff, backup, persetujuan eksplisit, lalu rencana deployment terpisah.

## Batasan

- Audit ini tidak mengubah `backend/src/member.ts`, `backend/src/index.ts`, `digiflazz-service.ts`, Worker, atau D1 produksi.
- Tidak ada API kasir yang aktif.
- Tidak ada transaksi Digiflazz yang dikirim.
- Aplikasi Windows tetap dalam mode aman sampai backend kasir teruji.
