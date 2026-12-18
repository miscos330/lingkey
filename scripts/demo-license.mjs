// Create a demo product and one license key on a LingKey server, for trying the examples.
//   LINGKEY_URL=http://127.0.0.1:8080 LINGKEY_ADMIN_PASSWORD=... node scripts/demo-license.mjs [product-code]
// Prints the product code and license key as JSON. Node 20+, no dependencies.
const baseUrl = (process.env.LINGKEY_URL || 'http://127.0.0.1:8080').replace(/\/+$/, '');
const user = process.env.LINGKEY_ADMIN_USER || 'admin';
const password = process.env.LINGKEY_ADMIN_PASSWORD;
const productCode = process.argv[2] || 'demo-app';
if (!password) { console.error('Set LINGKEY_ADMIN_PASSWORD.'); process.exit(1); }

async function call(path, { method = 'GET', body, session } = {}) {
  const headers = {};
  if (body !== undefined) headers['content-type'] = 'application/json';
  if (session) { headers.cookie = session.cookie; if (method !== 'GET') headers['x-qg-csrf'] = session.csrf; }
  const res = await fetch(baseUrl + path, { method, headers, body: body === undefined ? undefined : JSON.stringify(body) });
  const data = await res.json().catch(() => ({}));
  return { res, data };
}

const login = await call('/admin/api/auth/login', { method: 'POST', body: { username: user, password } });
if (!login.res.ok) { console.error('Login failed:', login.res.status, login.data.error); process.exit(1); }
const cookie = login.res.headers.getSetCookie().find((c) => c.startsWith('qg_admin='))?.split(';', 1)[0];
const session = { cookie, csrf: login.data.csrf_token };

const products = await call('/admin/api/products', { session });
let product = (products.data.items ?? []).find((p) => p.code === productCode);
if (!product) {
  const created = await call('/admin/api/products', {
    method: 'POST', session,
    body: { code: productCode, name: 'Demo App', default_max_seats: 2, default_lease_ttl_seconds: 3600, default_grace_seconds: 300 },
  });
  if (created.res.status !== 201) { console.error('Create product failed:', created.res.status, created.data.error); process.exit(1); }
  product = created.data;
}

const lic = await call('/admin/api/licenses', { method: 'POST', session, body: { product_id: product.id, count: 1, label: 'demo', duration_days: 30 } });
if (lic.res.status !== 201) { console.error('Issue license failed:', lic.res.status, lic.data.error); process.exit(1); }
console.log(JSON.stringify({ product_code: productCode, license_key: lic.data.items[0].license_key }));
