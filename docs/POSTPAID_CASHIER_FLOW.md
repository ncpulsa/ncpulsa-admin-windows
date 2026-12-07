# Cashier Postpaid Transaction Flow

## Scope

Postpaid is a separate transaction lifecycle. It must not call the prepaid quote/commit adapter or send a prepaid `buyer_sku_code` transaction.

Supported service examples are PLN postpaid and other Digiflazz postpaid billers explicitly present in the server catalog. The server is authoritative for product type, provider SKU, price, fee, customer identity, and bill amount.

## Required cashier workflow

1. Select a catalog product whose normalized `product_type` is `postpaid`.
2. Enter and validate the customer number.
3. Call a dedicated postpaid inquiry endpoint. No wallet debit, cash collection, sale reservation, or provider payment occurs at this stage.
4. Display provider-verified subscriber name, customer number, bill period, tariff/power when returned, bill amount, admin fee, total payable, and inquiry expiry. Never fabricate missing identity data.
5. Require explicit cashier confirmation. Show the exact final amount and customer identity before enabling payment.
6. Server revalidates the inquiry snapshot, product status/type/SKU, expiry, amount, and payment authorization. A changed/expired bill requires a fresh inquiry and new confirmation.
7. Submit the dedicated postpaid payment command with a server-generated stable reference and idempotency protection.
8. Record success, pending/unknown, or failure. Pending/unknown is rechecked using the same provider reference; it must never create a second payment request.
9. Print a receipt only when success is confirmed. Pending/unknown receipts must be clearly marked as not settled.

## API contract to implement

All routes are under `/api/cashier/postpaid` and require cashier permissions plus authenticated desktop identity.

- `POST /inquiries`: `{ product_id, customer_no }` -> provider inquiry snapshot and opaque `inquiry_id`.
- `GET /inquiries/:id`: fetch only the authenticated cashier's inquiry and its current expiry/status.
- `POST /payments`: `{ inquiry_id, payment_method, cash_received?, authorization_id?, idempotency_key }` -> one durable payment attempt.
- `POST /payments/:id/recheck`: status-only check using the original provider reference. Never dispatch a new payment.
- `GET /history`: paginated postpaid-only cashier history.

The inquiry response must normalize provider fields: `customer_name`, `customer_no`, `bill_period`, `tariff`, `bill_amount`, `admin_fee`, `total_amount`, `provider_cost`, `expires_at`, `status`, and a safe `message`. Preserve a bounded raw provider snapshot server-side for audit, but do not expose credentials or unfiltered raw responses to the desktop.

## Server-side invariants

- Inquiry and payment are separate endpoints and separate provider commands (`inq-pasca` then `pay-pasca`).
- Reject any product that is not active, provider-enabled, and explicitly `postpaid`.
- Payment loads the stored inquiry by ID and cashier ID. It never trusts an amount, customer name, SKU, customer number, or provider reference supplied by the desktop.
- The stored inquiry must be successful, unexpired, unpaid, and match the current product and customer number.
- Recheck the provider inquiry before payment where supported. If payable total or subscriber identity differs, return a conflict and require a new inquiry/confirmation.
- Cash payment validates received cash against the server-calculated total and returns change.
- Member-wallet payment requires one-time approval bound to the exact inquiry, member, and amount. Never request or store the member password on the cashier PC.
- Persist an idempotency key and durable reservation before provider dispatch. Retries return the existing attempt and do not dispatch another payment.
- Pending/unknown outcomes retain the original reference and must not be refunded or charged again until reconciled. Failed wallet payments use the existing atomic refund path.
- Closing a cashier shift is blocked while a postpaid payment is unresolved.
- Keep production provider dispatch disabled in development until explicitly approved.

## UI requirements

The postpaid screen must not show the prepaid product picker/payment form as if it were the same flow. Use a dedicated inquiry panel, bill detail panel, explicit confirmation, and payment result state. Disable payment until inquiry succeeds and all server-derived bill details are visible. On expiry or amount mismatch, clear confirmation and require a new inquiry.

## Release gate

Do not enable live postpaid payment in the Windows app until backend endpoints, schema migration, device authentication, permission checks, concurrency/idempotency tests, Digiflazz sandbox/controlled tests, receipt tests, and shift-close blocking tests all pass. No production Worker deployment or D1 migration is authorized by this document.