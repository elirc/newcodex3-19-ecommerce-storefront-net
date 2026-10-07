# E-Commerce Storefront (.NET) Upskill Notes

This is the ASP.NET Core + React twin of the TypeScript `19-ecommerce-storefront` app (also a standalone repo, [elirc/newcodex3-19-ecommerce-storefront](https://github.com/elirc/newcodex3-19-ecommerce-storefront)). It is much smaller than the TypeScript version: one [Program.cs](../server/Program.cs) (146 lines) with in-memory collections, no database, no Stripe SDK, and no auth. Read it to learn the shape of the storefront rules in C#, and to practice spotting where an in-memory prototype differs from production.

## Before You Start

- [EcommerceStorefront.Api.csproj](../server/EcommerceStorefront.Api.csproj) targets `net8.0` with the Web SDK and has zero `PackageReference`s, so a `dotnet run --project server` should be all it needs. That was **not** run for this guide.
- All state lives in process memory ([Program.cs](../server/Program.cs#L8-L25)) and resets on restart.
- The client ([App.tsx](../client/src/App.tsx)) never calls the API (`fetch` appears 0 times in `client/src`). Its catalog is a separate hardcoded copy.
- There are no tests. Every exercise below is checkable with `grep` or by reading.

## API Map

`grep -c "app.Map" server/Program.cs` prints `7`:

| Route | Lines | What it does |
| --- | --- | --- |
| `GET /api/products` | [L27](../server/Program.cs#L27) | Returns the in-memory catalog (2 products, 5 variants) |
| `GET /api/carts/{cartId}` | [L29](../server/Program.cs#L29) | Gets or creates a cart for any id string |
| `POST /api/carts/{cartId}/items` | [L31-L49](../server/Program.cs#L31-L49) | 404 for unknown variant, 400 for quantity < 1, then adds or increments. **No stock check** |
| `POST /api/carts/merge` | [L51-L64](../server/Program.cs#L51-L64) | Moves guest lines into the user cart and clears the guest cart (the cart object stays) |
| `POST /api/checkout` | [L66-L96](../server/Program.cs#L66-L96) | Under `inventoryLock`: verify all stock, decrement all, compute total from server prices, create `PendingPayment` order, clear cart, return a fake `https://stripe.test/...` URL |
| `POST /api/webhooks/stripe` | [L98-L109](../server/Program.cs#L98-L109) | Dedupes on `EventId` with `ConcurrentDictionary.TryAdd`, then sets `Paid` for `checkout.session.completed` |
| `GET /api/users/{userId}/orders` | [L111](../server/Program.cs#L111) | Order history for any user id |

## What Holds Up

- **Money in integer cents.** `PriceCents` and `TotalCents` are `int` ([L122](../server/Program.cs#L122), [L136](../server/Program.cs#L136)).
- **Server-computed total.** Checkout sums `variant.PriceCents * item.Quantity` from the server catalog ([L85-L89](../server/Program.cs#L85-L89)); the request carries no price.
- **Check-all-then-decrement-all.** Checkout validates every line before mutating any ([L73-L83](../server/Program.cs#L73-L83)), so an insufficient line returns 409 without a partial decrement.
- **Webhook dedupe primitive.** `TryAdd` ([L100](../server/Program.cs#L100)) is atomic, so two concurrent deliveries of one event cannot both proceed. (The TypeScript twin's `findUnique`-then-`create` does not have this property.)

## What Is Missing Or Wrong (Compared With The Notes You May Read Elsewhere)

| Claim you might expect | What the code actually does |
| --- | --- |
| "Idempotency key per checkout attempt" | `CheckoutRequest` declares `IdempotencyKey` ([L143](../server/Program.cs#L143)) but nothing reads it. Two identical checkout posts create two orders if the cart is refilled in between |
| "Lock the relevant variant rows" | One process-wide `lock (inventoryLock)` ([L71](../server/Program.cs#L71)). Correct for a single instance, useless across two |
| "Verified Stripe webhooks" | No signature check; any caller can post `{ eventId, type: "checkout.session.completed", orderId }` and mark an order paid |
| "Admin product writes require elevated roles" | There are no product write endpoints and no roles at all |
| Ownership | `UserId` comes from the request body ([L143](../server/Program.cs#L143)); `/api/users/{userId}/orders` returns anyone's orders |

Concurrency details worth explaining in an interview:

- `carts` is a `ConcurrentDictionary`, but each cart's `Items` is a plain `List<CartItem>`. Add-item and merge mutate it **without** `inventoryLock`, while checkout enumerates it **inside** the lock. A concurrent add during checkout can throw "Collection was modified".
- `orders` is a plain `List<Order>`: written inside the lock at checkout, read without it in the webhook ([L105](../server/Program.cs#L105)) and the history endpoint.
- The webhook consumes the event id **before** looking up the order ([L100-L106](../server/Program.cs#L100-L106)). If the order id is wrong, it returns 404, and a corrected retry with the same event id is answered `duplicate = true`.

## Exercises

1. **Find the unused idempotency key.** Goal: show the request field is never used.
   **Check:** `grep -n "IdempotencyKey" server/Program.cs` prints only line 143 (the record). Sketch how you would use it: a `ConcurrentDictionary<string, CheckoutResult>` checked before taking the lock.

2. **Add a stock check to add-to-cart on paper.** Goal: reject an add when `existing.Quantity + request.Quantity > variant.Inventory`.
   **Check:** the guard belongs between [L35](../server/Program.cs#L35) and [L37](../server/Program.cs#L37); explain why checkout must still re-check (inventory can change after the add).

3. **Count the locks.** Goal: list every place shared state is mutated and whether it is under a lock.
   **Check:** `grep -n "lock (" server/Program.cs` prints only line 71. Your list should include cart item mutations at L41/L45 and L58/L59/L62, inventory at L82, orders at L91, and order status at L107.

4. **Mock vs server parity.** Goal: compare the client catalog with the server catalog.
   **Check:** `grep -n "new Variant" server/Program.cs` prints 5 lines; `grep -n "inventory:" client/src/App.tsx` shows only 3 variants (`v-shirt-blue-l` and `v-bag-olive` are missing on the client), and the product descriptions differ.

5. **Find unused statuses.** Goal: list `OrderStatus` values the code never assigns.
   **Check:** `grep -n "Fulfilled\|Cancelled" server/Program.cs` prints only the enum on line 146.

6. **Write the webhook fix.** Goal: reorder [L98-L109](../server/Program.cs#L98-L109) so a bad order id does not burn the event id.
   **Check:** in your version `TryAdd` runs only after the order is found (or is removed again on failure), and you can say why that is still not enough without signature verification.

## Interview Prompts

- How do you prevent overselling the last item when you run two API instances? (The `lock` here does not.)
- Why should payment status come from the webhook, not the `success_url` redirect?
- How would you reconcile a payment that succeeded after your server timed out?
- What happens to the guest cart if the merge throws halfway? (Here: lines already copied stay copied; there is no transaction.)

## Next Steps (From The README)

Replace the collections with EF Core + Postgres, put Stripe behind an `IPaymentGateway`, add order status transitions, and add tests for merge and oversell. When you do, compare your design with the TypeScript twin's Prisma transaction and its known gaps.

## Verification Notes

Re-verified on 2026-10-06 by reading every file in this repo. All grep checks above were executed and their outputs quoted. `dotnet` was not run; buildability is inferred from the csproj only.
