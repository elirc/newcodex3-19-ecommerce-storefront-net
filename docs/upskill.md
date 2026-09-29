# E-Commerce Storefront Upskill Notes

## Core patterns

- Store prices, totals, discounts, and tax in integer minor units. Never use binary floating point for money.
- Model guest carts with a durable anonymous cart ID stored in a cookie.
- Merge guest cart lines into the authenticated user's cart after login.
- Decrement inventory inside a transaction and lock the relevant variant rows.
- Fulfill paid orders from verified Stripe webhooks, not from client redirects.

## Production checklist

- Unique idempotency key per checkout attempt.
- Unique processed webhook event ID table.
- Product variant inventory checked again at checkout time.
- Order status transitions are explicit and audited.
- Admin product writes require elevated roles.

## Interview prompts

- How do you prevent overselling the last item?
- Why should the webhook create fulfillment side effects instead of the frontend?
- How would you reconcile a payment that succeeded after your server timed out?
- What happens to the guest cart when login fails halfway through merge?
