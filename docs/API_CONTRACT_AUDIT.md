# Audit Kontrak API Kasir — 7 Desember 2026

Dokumen ini membandingkan metode pada `NcPulsaApiClient.cs` dengan router backend pada branch `feature/cashier-backend-foundation`. Audit hanya membaca source code; tidak melakukan request transaksi ke server, migration, atau deployment.

## Hasil pencocokan

| Client Windows | Endpoint backend | Hasil |
|---|---|---|
| `GetCashierCatalogAsync` | `GET /api/cashier/catalog` | Cocok: `items`, field produk, filter `limit/offset/search/category` |
| `CreateCashierQuoteAsync` | `POST /api/cashier/quotes` | Cocok: `product_id`, `destination`, `payment_method`, `member_id`; backend mengembalikan objek `quote` |
| `CreateCashierAuthorizationAsync` | `POST /api/cashier/quotes/:id/authorization` | Cocok: backend mengembalikan `authorization.id/token/expires_at` |
| `GetCashierAuthorizationAsync` | `GET /api/cashier/quotes/:id/authorization` | Cocok: backend mengembalikan objek `authorization` |
| `CommitCashierSaleAsync` | `POST /api/cashier/sales/commit` | Cocok: body dan header `Idempotency-Key` diterima backend |
| `GetCashierHistoryAsync` | `GET /api/cashier/history` | Cocok: `items`, `total`, `limit`, `offset` dan field riwayat cocok |
| `ResumeCashierSaleAsync` | `POST /api/cashier/sales/:id/resume` | Cocok: endpoint pemulihan hanya untuk status `created` |
| `RecheckCashierSaleAsync` | `POST /api/cashier/sales/:id/recheck` | Cocok: endpoint pemeriksaan status transaksi |
| `GetCashierStaffAsync` | `GET /api/cashiers/staff` | Cocok: backend mengembalikan `items` |
| `CreateCashierStaffAsync` | `POST /api/cashiers/staff` | Cocok: body `username/display_name/email/password` |
| `UpdateCashierStaffAsync` | `PATCH /api/cashiers/staff/:id` | Cocok: backend menerima `status` dan/atau `display_name`; client menghilangkan field null |
| `GetCashierSalesAsync` | `GET /api/cashiers/sales` | Cocok: filter tanggal/status/kasir dan paginasi |
| `GetCashierReportsAsync` | `GET /api/cashiers/reports` | Cocok: filter `from/to`; backend mengembalikan `totals/by_cashier/daily` |
| `GetCashierActivityAsync` | `GET /api/cashiers/activity` | Cocok: backend mengembalikan `items` |

## Batasan yang masih harus diselesaikan

1. **Belum ada build setelah penambahan metode API.** Kompilasi .NET 10 dan pengujian WPF harus dijalankan pada PC pengembang yang memiliki SDK .NET 10.
2. **Belum ada pengujian integrasi.** Kecocokan di atas adalah pencocokan source code, bukan bukti bahwa endpoint sudah aktif di Worker produksi.
3. **Paginasi UI belum diterapkan.** Client saat ini meminta halaman pertama (100 item) untuk katalog, riwayat, dan daftar penjualan admin. UI perlu kontrol halaman atau pemuatan bertahap sebelum dipakai pada katalog/riwayat besar.
4. **Keamanan identitas aplikasi native belum final.** Header `Origin` yang dikirim aplikasi desktop bukan bukti identitas aplikasi. Jangan menganggap allow-list Origin sebagai autentikasi perangkat. Sesi tetap harus dibatasi oleh autentikasi dan permission server; rancangan autentikasi desktop perlu ditinjau sebelum pemakaian banyak komputer.
5. **Pascabayar belum didukung alur kasir ini.** Backend quote secara eksplisit menolak produk selain prabayar. Pascabayar memerlukan alur inquiry, snapshot tagihan, otorisasi, dan settlement tersendiri.

## Keputusan aman

- Metode API client tetap menjadi lapisan koneksi dan belum dihubungkan ke tombol transaksi/penjualan.
- Jangan jalankan migration `0023`/`0024`, jangan deploy Worker, dan jangan aktifkan transaksi kasir produksi tanpa persetujuan eksplisit serta hasil pengujian.
- Jangan mengirim order baru untuk transaksi berstatus `queued`, `pending`, atau `unknown`; gunakan pemeriksaan status dengan referensi provider yang sama.
