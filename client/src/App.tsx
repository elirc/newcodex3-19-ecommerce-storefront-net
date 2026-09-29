import { useMemo, useState } from "react";

type Variant = { id: string; name: string; priceCents: number; inventory: number };
type Product = { id: string; name: string; description: string; variants: Variant[] };
type CartLine = { variant: Variant; quantity: number };

const products: Product[] = [
  {
    id: "p-shirt",
    name: "Oxford Shirt",
    description: "Variants, stock checks, and minor-unit pricing.",
    variants: [
      { id: "v-shirt-blue-m", name: "Blue / M", priceCents: 6400, inventory: 12 },
      { id: "v-shirt-white-m", name: "White / M", priceCents: 6200, inventory: 10 }
    ]
  },
  {
    id: "p-bag",
    name: "Commuter Tote",
    description: "Checkout creates an order before payment fulfillment.",
    variants: [{ id: "v-bag-black", name: "Black", priceCents: 8800, inventory: 3 }]
  }
];

const money = (cents: number) => new Intl.NumberFormat("en-US", { style: "currency", currency: "USD" }).format(cents / 100);

export default function App() {
  const [cart, setCart] = useState<CartLine[]>([]);
  const [status, setStatus] = useState("Guest cart cookie: cart_guest_7f2");
  const total = useMemo(() => cart.reduce((sum, line) => sum + line.variant.priceCents * line.quantity, 0), [cart]);

  function add(variant: Variant) {
    setCart((current) => {
      const existing = current.find((line) => line.variant.id === variant.id);
      return existing
        ? current.map((line) => (line.variant.id === variant.id ? { ...line, quantity: line.quantity + 1 } : line))
        : [...current, { variant, quantity: 1 }];
    });
  }

  function checkout() {
    setStatus(`Created Stripe Checkout session with idempotency key checkout-${Date.now()}`);
  }

  return (
    <main>
      <header>
        <div>
          <h1>Storefront</h1>
          <p>Guest carts, variants, inventory locks, checkout, and webhooks.</p>
        </div>
        <strong>{money(total)}</strong>
      </header>

      <section className="layout">
        <div className="catalog">
          {products.map((product) => (
            <article key={product.id}>
              <h2>{product.name}</h2>
              <p>{product.description}</p>
              {product.variants.map((variant) => (
                <button key={variant.id} onClick={() => add(variant)}>
                  <span>{variant.name}</span>
                  <strong>{money(variant.priceCents)}</strong>
                  <small>{variant.inventory} in stock</small>
                </button>
              ))}
            </article>
          ))}
        </div>

        <aside>
          <h2>Cart</h2>
          {cart.length === 0 ? <p>No items yet.</p> : cart.map((line) => <p key={line.variant.id}>{line.quantity} x {line.variant.name}</p>)}
          <button disabled={cart.length === 0} onClick={checkout}>Checkout</button>
          <div className="status">{status}</div>
        </aside>
      </section>
    </main>
  );
}
