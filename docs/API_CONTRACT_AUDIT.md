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
3. **Paginasi client dasar sudah tersedia, UI belum diterapkan.** Method katalog, riwayat kasir, dan daftar penjualan admin kini menerima `offset` dan `limit` (dibatasi 1–100) dan meneruskan parameter tersebut ke backend. Form UI belum menyediakan navigasi halaman dan method katalog/riwayat masih mengembalikan daftar item tanpa metadata `total`; sebelum UI produksi, tambahkan model hasil halaman `{ items, total, limit, offset }` agar navigasi tidak menebak jumlah data.
4. **Keamanan identitas aplikasi native belum final.** Header `Origin` yang dikirim aplikasi desktop bukan bukti identitas aplikasi. Jangan menganggap allow-list Origin sebagai autentikasi perangkat. Sesi tetap harus dibatasi oleh autentikasi dan permission server; rancangan autentikasi desktop perlu ditinjau sebelum pemakaian banyak komputer.
5. **Pascabayar belum didukung alur kasir ini.** Backend quote secara eksplisit menolak produk selain prabayar. Pascabayar memerlukan alur inquiry, snapshot tagihan, otorisasi, dan settlement tersendiri.

## Keputusan aman

- Metode API client tetap menjadi lapisan koneksi dan belum dihubungkan ke tombol transaksi/penjualan.
- Jangan jalankan migration `0023`/`0024`, jangan deploy Worker, dan jangan aktifkan transaksi kasir produksi tanpa persetujuan eksplisit serta hasil pengujian.
- Jangan mengirim order baru untuk transaksi berstatus `queued`, `pending`, atau `unknown`; gunakan pemeriksaan status dengan referensi provider yang sama.


## Pembaruan 7 Desember 2026 — paginasi client

Commit `a684872`: `GetCashierCatalogAsync`, `GetCashierHistoryAsync`, dan `GetCashierSalesAsync` menerima `offset` dan `limit`. Client menormalkan offset minimum 0 dan limit 1–100 agar parameter tetap sesuai batas backend. Ini menyiapkan pemuatan bertahap, tetapi belum membuat kontrol halaman pada UI dan belum diuji dengan build .NET.


## Pembaruan 7 Desember 2026 — model halaman

Commit `990603f` menambahkan `PagedResult<T>` dengan `Items`, `Total`, `Limit`, `Offset`, `CurrentPage`, `TotalPages`, `HasPreviousPage`, `HasNextPage`, serta offset navigasi. Ditambahkan method `GetCashierCatalogPageAsync` dan `GetCashierHistoryPageAsync`. Method daftar lama tetap dipertahankan sebagai wrapper agar pemanggil yang sudah ada tidak rusak.

UI belum memakai navigasi halaman; implementasi ini menyiapkan kontrak data saja. Kompilasi .NET dan pengujian API belum dijalankan di lingkungan ini.
