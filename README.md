# NcPulsa Admin Windows

A separate native Windows desktop application for NcPulsa counter operations and staff administration.

## Technology
- C# / .NET with WPF native Windows desktop controls.
- No WebView or Electron.
- Shared central backend; each PC is a client, not a server.
- Build and package locally on Windows; GitHub Actions is not required.

## Roles
- Main Admin: full administrative access.
- Cashier: permitted counter transactions, receipt printing, and own transaction history.
- Cashiers must not access price management, provider credentials, member management, or server settings.
- Enforce roles and permissions on the server, not only in the UI.

## Planned screens
1. Sign in
2. Dashboard and quick transaction menu
3. Pulsa and data packages
4. PLN token and PLN postpaid
5. Other supported bill payments
6. Transaction result and receipt printing
7. Cashier transaction history
8. Admin staff, roles, activity, and all cashier transactions

## Safety
This repository is separate from the existing NcPulsa web admin, Android app, Cloudflare Worker, and D1 production database. Do not change those systems or run production migrations without explicit approval and a compatibility plan. Before integration, inspect existing API routes, authentication, request/response formats, and schema.

## Development plan
1. Confirm UI design and navigation.
2. Create the WPF solution and reusable UI components.
3. Implement authentication against a safe test environment.
4. Integrate transaction flows after API compatibility is verified.
5. Test multiple PCs, permissions, errors, and receipt printing.
6. Produce a Windows installer through a local build.

Target: Windows 10 and later, subject to the selected .NET deployment configuration.
