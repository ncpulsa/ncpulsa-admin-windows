# Rancangan Database Kasir NcPulsa (D1)

Status: DRAFT — untuk review teknis. File ini bukan migrasi aktif dan tidak boleh dijalankan ke D1 produksi.

## Temuan skema saat ini

Audit terhadap `database/migrations/0001_initial.sql` pada repositori panel menemukan:

- `admins.id`, `products.id`, `users.id`, dan `transactions.id` menggunakan TEXT.
- `transactions.user_id` wajib diisi dan memiliki foreign key ke `users(id)`.
- `wallets` dan `wallet_ledger` adalah ledger saldo milik member.
- `transactions` menyimpan transaksi provider member, bukan model penjualan loket tunai.
- Role Kasir belum ada pada seed role saat ini.

Karena itu, transaksi tunai tidak boleh dipaksa masuk ke `transactions` dengan membuat akun member palsu. Rancangan ini menambahkan model penjualan kasir terpisah. Integrasi pengiriman ke provider harus memakai service provider bersama yang dirancang ulang/diadaptasi secara teruji; jangan menyalin logika pembelian member atau langsung menulis ke tabel lama.

## Model data yang diusulkan

### 1. `cashier_sales`

Satu baris untuk satu penjualan loket. Menyimpan snapshot harga saat transaksi dibuat, identitas kasir, metode pembayaran, status pembayaran, dan referensi transaksi provider jika sudah terintegrasi.

Kolom yang diusulkan:

| Kolom | Tipe | Aturan / tujuan |
|---|---|---|
| id | TEXT | UUID penjualan |
| cashier_admin_id | TEXT | FK ke admins.id |
| workstation_label | TEXT | Label komputer kasir, bukan faktor autentikasi |
| idempotency_key | TEXT | Kunci unik per kasir untuk mencegah transaksi ganda |
| product_id | TEXT | FK ke products.id |
| product_name_snapshot | TEXT | Nama produk saat transaksi |
| provider_sku_snapshot | TEXT | SKU saat transaksi, jika ada |
| destination | TEXT | Nomor tujuan / ID pelanggan |
| cost_price | INTEGER | Snapshot modal server |
| selling_price | INTEGER | Snapshot harga jual server |
| payment_method | TEXT | cash atau member_wallet |
| payment_status | TEXT | unpaid, paid, refunded |
| cash_received | INTEGER | Wajib untuk cash; NULL untuk wallet |
| change_amount | INTEGER | Kembalian hasil validasi server |
| member_user_id | TEXT | FK users.id hanya untuk member_wallet |
| member_authorization_id | TEXT | Referensi otorisasi sekali pakai |
| provider_transaction_id | TEXT | Referensi hasil integrasi provider, nullable selama tahap awal |
| provider_ref | TEXT | Referensi unik provider jika sudah dibuat |
| provider_status | TEXT | not_submitted, pending, success, failed |
| sale_status | TEXT | created, paid, submitted, pending, success, failed, cancelled, refunded |
| created_at / updated_at | TEXT | ISO timestamp |

Constraint penting:
- `UNIQUE(cashier_admin_id, idempotency_key)`.
- `payment_method` hanya `cash` atau `member_wallet`.
- Tunai mewajibkan `cash_received >= selling_price`, `member_user_id IS NULL`, dan `member_authorization_id IS NULL`.
- Wallet mewajibkan `member_user_id` dan otorisasi valid; `cash_received` harus NULL dan `change_amount=0`.
- Nominal harga tidak boleh negatif.
- Status dibatasi ke daftar yang ditentukan.
- Harga dan modal diambil dari server, bukan dipercaya dari klien.

### 2. `cashier_member_authorizations`

Menyimpan otorisasi pembayaran wallet sekali pakai. Token mentah tidak disimpan; hanya hash token.

Kolom:
- `id` TEXT PRIMARY KEY
- `member_user_id` TEXT NOT NULL REFERENCES users(id)
- `token_hash` TEXT NOT NULL UNIQUE
- `expires_at` TEXT NOT NULL
- `used_at` TEXT
- `used_by_cashier_admin_id` TEXT REFERENCES admins(id)
- `consumed_sale_id` TEXT
- `created_at` TEXT NOT NULL

Token harus dibuat/disetujui melalui kanal member yang terautentikasi, dibatasi masa berlaku singkat, terikat ke konteks transaksi (minimal member, tujuan, dan nominal/produk atau challenge transaksi), hanya dapat digunakan satu kali, serta diverifikasi dan dikonsumsi secara atomik. Jangan mengandalkan QR statis yang bisa dipakai ulang. Bentuk challenge final harus ditetapkan sebelum implementasi.

### 3. `cashier_sale_events`

Append-only event log untuk jejak perubahan:
- `id` TEXT PRIMARY KEY
- `sale_id` TEXT NOT NULL REFERENCES cashier_sales(id)
- `actor_admin_id` TEXT REFERENCES admins(id)
- `event_type` TEXT NOT NULL
- `from_status` TEXT
- `to_status` TEXT
- `details_json` TEXT
- `created_at` TEXT NOT NULL

Event log tidak boleh diubah oleh akun kasir. Aksi koreksi harus menjadi event baru, bukan menghapus jejak sebelumnya.

## SQL draft (belum dijalankan)

SQL ini sengaja hanya membuat tabel tambahan. Sebelum dijadikan migrasi resmi, perlu review panjang kolom, index, aturan status, dan integrasi transaksi provider.

```sql
PRAGMA foreign_keys = ON;

CREATE TABLE cashier_sales (
  id TEXT PRIMARY KEY,
  cashier_admin_id TEXT NOT NULL REFERENCES admins(id),
  workstation_label TEXT,
  idempotency_key TEXT NOT NULL,
  product_id TEXT NOT NULL REFERENCES products(id),
  product_name_snapshot TEXT NOT NULL,
  provider_sku_snapshot TEXT,
  destination TEXT NOT NULL,
  cost_price INTEGER NOT NULL CHECK(cost_price >= 0),
  selling_price INTEGER NOT NULL CHECK(selling_price >= 0),
  payment_method TEXT NOT NULL CHECK(payment_method IN ('cash','member_wallet')),
  payment_status TEXT NOT NULL CHECK(payment_status IN ('unpaid','paid','refunded')),
  cash_received INTEGER,
  change_amount INTEGER NOT NULL DEFAULT 0 CHECK(change_amount >= 0),
  member_user_id TEXT REFERENCES users(id),
  member_authorization_id TEXT,
  provider_transaction_id TEXT,
  provider_ref TEXT UNIQUE,
  provider_status TEXT NOT NULL DEFAULT 'not_submitted'
    CHECK(provider_status IN ('not_submitted','pending','success','failed')),
  sale_status TEXT NOT NULL DEFAULT 'created'
    CHECK(sale_status IN ('created','paid','submitted','pending','success','failed','cancelled','refunded')),
  created_at TEXT NOT NULL,
  updated_at TEXT NOT NULL,
  UNIQUE(cashier_admin_id, idempotency_key),
  CHECK (
    (payment_method = 'cash'
      AND cash_received IS NOT NULL
      AND cash_received >= selling_price
      AND member_user_id IS NULL
      AND member_authorization_id IS NULL)
    OR
    (payment_method = 'member_wallet'
      AND cash_received IS NULL
      AND change_amount = 0
      AND member_user_id IS NOT NULL
      AND member_authorization_id IS NOT NULL)
  )
);

CREATE INDEX idx_cashier_sales_cashier_date
  ON cashier_sales(cashier_admin_id, created_at DESC);
CREATE INDEX idx_cashier_sales_status_date
  ON cashier_sales(sale_status, created_at DESC);
CREATE INDEX idx_cashier_sales_payment_method_date
  ON cashier_sales(payment_method, created_at DESC);

CREATE TABLE cashier_member_authorizations (
  id TEXT PRIMARY KEY,
  member_user_id TEXT NOT NULL REFERENCES users(id),
  token_hash TEXT NOT NULL UNIQUE,
  challenge_hash TEXT NOT NULL,
  expires_at TEXT NOT NULL,
  used_at TEXT,
  used_by_cashier_admin_id TEXT REFERENCES admins(id),
  consumed_sale_id TEXT REFERENCES cashier_sales(id),
  created_at TEXT NOT NULL
);

CREATE INDEX idx_cashier_auth_member_expiry
  ON cashier_member_authorizations(member_user_id, expires_at);

CREATE TABLE cashier_sale_events (
  id TEXT PRIMARY KEY,
  sale_id TEXT NOT NULL REFERENCES cashier_sales(id),
  actor_admin_id TEXT REFERENCES admins(id),
  event_type TEXT NOT NULL,
  from_status TEXT,
  to_status TEXT,
  details_json TEXT,
  created_at TEXT NOT NULL
);

CREATE INDEX idx_cashier_sale_events_sale_date
  ON cashier_sale_events(sale_id, created_at ASC);
```

## Hal yang belum boleh diputuskan otomatis

1. **Integrasi provider:** tabel `transactions` lama memerlukan `user_id`; perlu desain service transaksi provider yang mendukung sumber member dan sumber loket tanpa merusak alur member. Belum ada perubahan pada tabel tersebut.
2. **Wallet member:** debit harus atomik bersama konsumsi otorisasi dan pencatatan penjualan. Perlu strategi D1 batch/conditional update dan uji race condition; jangan melakukan debit melalui endpoint member dari sesi kasir.
3. **Tunai:** tentukan kapan uang dianggap diterima. Rekomendasi: kasir konfirmasi penerimaan uang sebelum provider dipanggil; jika provider gagal, sale ditandai gagal dan proses pengembalian uang dicatat sebagai refund tunai.
4. **Pending provider:** jangan mengirim ulang order otomatis hanya karena timeout. Lakukan cek status berdasarkan referensi awal dan idempotency.
5. **Karyawan:** role Kasir dan permission terpisah harus ditambahkan melalui migrasi terencana. Jangan memberi role kasir permission provider, pricing, wallet management, atau settings.
6. **Multi-PC:** workstation label hanya untuk audit; autentikasi tetap berdasarkan sesi akun dan server.
7. **Privasi:** jangan menyimpan token mentah, password member, atau rahasia provider di tabel penjualan.

## Urutan implementasi yang aman

1. Review rancangan tabel dan status pembayaran.
2. Tetapkan alur challenge QR/token wallet yang sekali pakai.
3. Buat migration file baru di branch pengembangan saja.
4. Implementasi API kasir di modul terpisah dan permission middleware khusus.
5. Bangun provider transaction service bersama tanpa mengubah perilaku endpoint member.
6. Jalankan test pada database/staging terpisah: tunai, wallet, saldo kurang, otorisasi kedaluwarsa/duplikat, klik ganda, timeout provider, pending, gagal, refund, dua kasir bersamaan, akun dinonaktifkan, dan akses lintas kasir.
7. Review diff penuh dan minta persetujuan sebelum deployment produksi.

## Batas pekerjaan

Dokumen ini hanya desain. SQL belum dieksekusi. Tidak ada perubahan pada Worker, D1, panel web, APK, atau provider produksi.
