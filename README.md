# 19. E-Commerce Storefront (.NET + React)

ASP.NET Core and React TypeScript learning clone for a storefront with variants, guest carts, checkout, order history, and admin product management.

## What is inside

- Minimal API showing products, variants, carts, login merge, checkout, order creation, inventory decrement, and webhook idempotency.
- React storefront with product selection, cart summary, and admin inventory snapshot.
- Docs covering money handling, transactional inventory, Stripe Checkout, and webhook safety.

## Production architecture

- Store money in integer minor units such as cents.
- Use database transactions and row locks when decrementing inventory.
- Create payment sessions through Stripe Checkout in test mode and fulfill through verified webhooks.
- Use idempotency keys for checkout creation and webhook event processing.

## Suggested next steps

1. Replace in-memory data with EF Core and Postgres.
2. Add Stripe SDK calls behind an `IPaymentGateway`.
3. Add order status transitions and admin inventory adjustments.
4. Add tests for guest cart merge and oversell prevention.
