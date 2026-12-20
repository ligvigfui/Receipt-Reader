import { after, before, test } from 'node:test'
import assert from 'node:assert/strict'
import { createServer } from 'vite'

let server
let Receipt
let ApiClient
let ApiRequestError

before(async () => {
  server = await createServer({ server: { middlewareMode: true }, logLevel: 'silent' })
  ;({ Receipt } = await server.ssrLoadModule('/src/DTOs/Receipt.ts'))
  ;({ ApiClient, ApiRequestError } = await server.ssrLoadModule('/src/utils/ApiClient.ts'))
})

after(async () => {
  await server?.close()
})

const analyzed = {
  id: 42,
  groupId: 5,
  language: 'hu-HU',
  vendor: { name: 'Test shop', address: { streetAddress: 'Main Street' } },
  transactionDateTime: '2026-12-12T10:30:45',
  items: [{ id: 7, name: 'Milk', originalRecognizedName: 'MILK', quantity: 2, measurement: 'pieces', pricePerQuantity: 1.5, price: 3 }],
  total: 3,
  analysisWarnings: ['Check quantity']
}

test('maps saved analysis into editable receipt fields without changing the local date', () => {
  const receipt = Receipt.from(analyzed)
  assert.equal(receipt.id, 42)
  assert.equal(receipt.vendor.name, 'Test shop')
  assert.equal(receipt.vendor.address.streetAddress, 'Main Street')
  assert.equal(receipt.transactionDateTime, '2026-12-12T10:30:45')
  assert.equal(receipt.items[0].name, 'Milk')
  assert.equal(receipt.items[0].quantity, 2)
  assert.equal(receipt.items[0].pricePerQuantity, 1.5)
  assert.deepEqual(receipt.analysisWarnings, ['Check quantity'])
  assert.equal(receipt.vendor.vendorHQ.name, '')
  assert.equal(Receipt.from({ ...analyzed, transactionDateTime: null }).transactionDateTime, null)
})

test('rejects invalid analysis instead of presenting it as saved', () => {
  assert.throws(() => Receipt.from(null), /invalid receipt/)
  assert.throws(() => Receipt.from({ ...analyzed, id: null }), /invalid receipt/)
  assert.throws(() => Receipt.from({ ...analyzed, items: [{ ...analyzed.items[0], measurement: 'unknown' }] }), /invalid receipt/)
})

test('serializes an edited receipt directly using the update contract', () => {
  const receipt = Receipt.from(analyzed)
  receipt.vendor.name = 'Edited shop'
  receipt.vendor.address.city = 'Town'
  receipt.vendor.vendorHQ.name = 'HQ'
  receipt.items[0].name = 'Oat milk'
  receipt.items[0].quantity = 3
  assert.equal(receipt.total, 4.5)
  const update = JSON.parse(JSON.stringify(receipt))
  assert.equal(update.id, 42)
  assert.equal(update.groupId, 5)
  assert.equal(update.language, 'hu-HU')
  assert.equal(update.transactionDateTime, '2026-12-12T10:30:45')
  assert.equal(update.vendor.name, 'Edited shop')
  assert.equal(update.vendor.address.city, 'Town')
  assert.equal(update.vendor.vendorHQ.name, 'HQ')
  assert.deepEqual(update.items[0], {
    id: 7, name: 'Oat milk', originalRecognizedName: 'MILK', quantity: 3, measurement: 'pieces', pricePerQuantity: 1.5
  })
  assert.equal('total' in update, false)
  receipt.transactionDateTime = null
  assert.equal(JSON.parse(JSON.stringify(receipt)).transactionDateTime, null)
})

test('maps a manually entered receipt for creation without analysis or item IDs', () => {
  const receipt = new Receipt()
  receipt.vendor.name = 'Manual shop'
  receipt.items[0].name = 'Bread'
  receipt.items[0].quantity = 2
  receipt.items[0].pricePerQuantity = 3
  const body = JSON.parse(JSON.stringify(receipt))
  assert.equal(body.id, null)
  assert.equal(body.vendor.name, 'Manual shop')
  assert.equal(body.vendor.address, null)
  assert.equal(body.vendor.vendorHQ, null)
  assert.deepEqual(body.items[0], {
    id: null, name: 'Bread', originalRecognizedName: null, quantity: 2, measurement: 'pieces', pricePerQuantity: 3
  })
})

test('posts image as multipart and surfaces API errors', async () => {
  const originalFetch = globalThis.fetch
  const originalStorage = Object.getOwnPropertyDescriptor(globalThis, 'localStorage')
  Object.defineProperty(globalThis, 'localStorage', {
    configurable: true,
    value: { getItem: () => 'token' }
  })
  try {
    const form = new FormData()
    form.append('image', new Blob(['image'], { type: 'image/png' }), 'receipt.png')
    globalThis.fetch = async (url, init) => {
      assert.match(url, /receipt\/analyze$/)
      assert.equal(init.method, 'POST')
      assert.equal(init.body, form)
      assert.equal(init.headers.get('Content-Type'), null)
      assert.equal(init.headers.get('Authorization'), 'Bearer token')
      return Response.json(analyzed, { status: 201 })
    }
    assert.equal((await ApiClient.postForm('receipt/analyze', form)).id, 42)

    globalThis.fetch = async (url, init) => {
      assert.match(url, /receipt$/)
      assert.equal(init.method, 'POST')
      assert.equal(init.headers.get('Content-Type'), 'application/json')
      assert.equal(init.headers.get('Authorization'), 'Bearer token')
      assert.deepEqual(JSON.parse(init.body), { vendor: { name: 'Manual shop' } })
      return Response.json(analyzed, { status: 201 })
    }
    assert.equal((await ApiClient.postJson('receipt', { vendor: { name: 'Manual shop' } })).id, 42)

    globalThis.fetch = async (url, init) => {
      assert.match(url, /account\/login$/)
      assert.equal(init.method, 'POST')
      assert.deepEqual(JSON.parse(init.body), { email: 'user@example.test', password: 'test-password' })
      return Response.json({ token: 'new-token' })
    }
    assert.equal((await ApiClient.postJson('account/login', { email: 'user@example.test', password: 'test-password' })).token, 'new-token')

    globalThis.fetch = async (url, init) => {
      assert.match(url, /receipts\?existing=1&search=milk\+bread&include=false$/)
      assert.equal(init.method, 'GET')
      return Response.json([{ id: 1 }, { id: 2 }])
    }
    assert.deepEqual(await ApiClient.get('receipts?existing=1', { search: 'milk bread', include: false, skipped: null }), [{ id: 1 }, { id: 2 }])

    globalThis.fetch = async (url, init) => {
      assert.match(url, /receipt\/42$/)
      assert.equal(init.method, 'PUT')
      assert.equal(init.headers.get('Content-Type'), 'application/json')
      assert.equal(init.headers.get('Authorization'), 'Bearer token')
      assert.deepEqual(JSON.parse(init.body), { id: 42, items: [] })
      return Response.json(analyzed)
    }
    assert.equal((await ApiClient.put('receipt/42', { id: 42, items: [] })).id, 42)

    globalThis.fetch = async (url, init) => {
      assert.match(url, /receipt\/42$/)
      assert.equal(init.method, 'DELETE')
      assert.equal(init.headers.get('Authorization'), 'Bearer token')
      return new Response(null, { status: 204 })
    }
    await ApiClient.delete('receipt/42')

    globalThis.fetch = async () => Response.json({ errors: ['Receipt not found.'] }, { status: 404 })
    await assert.rejects(ApiClient.delete('receipt/42'), error =>
      error instanceof ApiRequestError && error.status === 404 && error.message === 'Receipt not found.')

    globalThis.fetch = async () => Response.json({ errors: ['Image is unreadable.'] }, { status: 400 })
    await assert.rejects(ApiClient.postForm('receipt/analyze', form), error =>
      error instanceof ApiRequestError && error.kind === 'http' &&
      error.status === 400 && error.message === 'Image is unreadable.')
    await assert.rejects(ApiClient.postJson('account/login', {}), error =>
      error instanceof ApiRequestError && error.kind === 'http' &&
      error.status === 400 && error.message === 'Image is unreadable.')
    const networkError = new Error('network failure')
    globalThis.fetch = async () => { throw networkError }
    await assert.rejects(ApiClient.postForm('other/endpoint', form), error =>
      error instanceof ApiRequestError && error.kind === 'network' &&
      error.message === 'Could not reach the server.' && error.originalError === networkError)
    globalThis.fetch = async () => new Response('invalid json', { status: 200 })
    await assert.rejects(ApiClient.postForm('other/endpoint', form), error =>
      error instanceof ApiRequestError && error.kind === 'invalid-response' &&
      error.message === 'The server returned an invalid response.')
  } finally {
    globalThis.fetch = originalFetch
    if (originalStorage) Object.defineProperty(globalThis, 'localStorage', originalStorage)
    else delete globalThis.localStorage
  }
})
