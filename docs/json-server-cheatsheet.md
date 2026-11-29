# JSON Server v1 Cheat Sheet (MDMS)

We use **json-server `1.0.0-beta.15`**. Its query syntax differs from older v0.x versions (no `_limit`, no `_order`, and no `?q=` full-text search).

---

## 1. How to Run

1. **Generate `db.json`** (only needed when resetting or updating seed data):
   ```bash
   npm run seed
   ```
2. **Start JSON Server** on port `3000` (Terminal 1):
   ```bash
   npm run server
   ```
3. **Start the Vite dev server** (Terminal 2):
   ```bash
   npm run dev
   ```

---

## 2. Query Syntax Reference

| Feature | Syntax | Notes |
|---|---|---|
| **Exact filter** | `?status=active&read=false` | Multiple params combine with AND |
| **Sort** | `?_sort=name` (asc), `?_sort=-name` (desc) | Prefix field with `-` for descending |
| **Pagination** | `?_page=1&_per_page=10` | Returns `{ first, prev, next, last, pages, items, data }`. `items` is total count; `data` is the array |
| **Plain list** | Omit `_page` | Returns a plain JSON array `[...]` |
| **Case-insensitive search** | `?ownerName:contains=ra` | Replaces old `?q=` (which does **not** work in v1) |
| **Comparisons** | `?amount:gte=1000`, `?timestamp:gte=2026-11-01&timestamp:lte=2026-11-30T23:59:59` | Supports `:gt`, `:gte`, `:lt`, `:lte`, `:ne` (works on numbers and ISO strings) |

---

## 3. Real Examples from MDMS

### Bills of demo customer (`U001`), newest first (paginated)
```http
GET /bills?userId=U001&_sort=-month&_page=1&_per_page=5
```
Or using `fetchPaginatedList` from `src/services/listQuery.ts`:
```ts
fetchPaginatedList<Bill>('/bills', {
  page: 1,
  limit: 5,
  sortBy: 'month',
  order: 'desc',
  filters: { userId: 'U001' },
});
```

### Unread notifications for demo customer (`U001`), newest first
```http
GET /notifications?userId=U001&read=false&_sort=-createdAt
```

### Meters in Mangalore (`Z01`) with search on owner name
```http
GET /meters?zoneId=Z01&ownerName:contains=rao&_sort=meterNumber&_page=1&_per_page=10
```
Or using `fetchPaginatedList`:
```ts
fetchPaginatedList<Meter>('/meters', {
  page: 1,
  limit: 10,
  sortBy: 'meterNumber',
  order: 'asc',
  search: 'rao',
  searchField: 'ownerName',
  filters: { zoneId: 'Z01' },
});
```
