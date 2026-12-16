# Order Management System

RESTful API untuk mengelola pesanan (order) yang dibangun menggunakan **ASP.NET Core, C#, Entity Framework Core, dan PostgreSQL**.

Aplikasi ini menyediakan fitur pengelolaan pesanan, validasi stok produk, perubahan status pesanan, serta mekanisme perlindungan terhadap duplikasi request dan concurrent access.

## Teknologi yang Digunakan

- **Backend:** ASP.NET Core Web API (.NET 10)
- **Bahasa Pemrograman:** C#
- **ORM:** Entity Framework Core
- **Database:** PostgreSQL
- **Database Provider:** Npgsql
- **API Documentation:** Swagger / OpenAPI
- **Testing:** xUnit

## Fitur Utama

### 1. Pengelolaan Pesanan

- Membuat pesanan baru dengan beberapa item produk.
- Mengambil detail pesanan berdasarkan ID.
- Menampilkan daftar pesanan dengan filter dan pagination.
- Memperbarui status pesanan sesuai aturan transisi.
- Membatalkan pesanan.
- Mengembalikan stok produk ketika pesanan dibatalkan.

### 2. Alur Status Pesanan

API menerapkan aturan perubahan status sebagai berikut:

| Status Saat Ini | Status Berikutnya yang Diizinkan |
|---|---|
| Pending | Confirmed, Cancelled |
| Confirmed | Shipped, Cancelled |
| Shipped | Delivered |
| Delivered | Tidak dapat diubah |
| Cancelled | Tidak dapat diubah |

Status `Delivered` dan `Cancelled` merupakan status akhir (terminal state).

### 3. Pengelolaan Stok Produk

- Stok produk dikurangi ketika pesanan berhasil dibuat.
- Pesanan ditolak apabila stok tidak mencukupi.
- Stok dikembalikan ketika pesanan yang memenuhi syarat dibatalkan.
- Sistem mencegah jumlah stok menjadi negatif.

## Struktur Arsitektur

Aplikasi menggunakan pendekatan layered architecture untuk memisahkan tanggung jawab antara API, business logic, dan akses database.

```text
order-management/
│
├── order-management-api/
│   ├── Controllers/
│   ├── DTOs/
│   ├── Data/
│   ├── Models/
│   ├── Services/
│   ├── Middleware/
│   ├── Migrations/
│   ├── Program.cs
│   └── appsettings.json
│
└── OrderManagement.Tests/
    └── Automated tests
```

Penjelasan setiap bagian:

- **Controllers:** Menangani HTTP request dan response.
- **Services:** Menangani business logic dan validasi proses pesanan.
- **Models:** Mendefinisikan entity yang digunakan dalam database.
- **DTOs:** Mendefinisikan struktur request dan response API.
- **Data:** Berisi konfigurasi Entity Framework Core DbContext.
- **Middleware:** Menangani kebutuhan lintas proses seperti correlation ID dan exception handling.
- **Migrations:** Mengelola perubahan struktur database.

## Cara Menjalankan Aplikasi

### Prasyarat

Pastikan perangkat sudah memiliki:

- .NET 10 SDK
- PostgreSQL
- Git

### 1. Clone Repository

```bash
git clone <repository-url>
cd order-management
```

### 2. Konfigurasi Database

Atur connection string PostgreSQL menggunakan .NET User Secrets atau environment variable.

Contoh menggunakan PowerShell:

```powershell
$env:ConnectionStrings__DefaultConnection="Host=localhost;Port=5432;Database=order_management_db;Username=postgres;Password=<your-password>"
```

Ganti `<your-password>` dengan password PostgreSQL yang digunakan pada lingkungan lokal.

**Catatan:** Jangan menyimpan password atau credential database di repository Git.

### 3. Menjalankan Database Migration

Masuk ke direktori project API:

```bash
cd order-management-api
```

Jalankan migration:

```bash
dotnet ef database update
```

Jika Entity Framework CLI belum tersedia:

```bash
dotnet tool install --global dotnet-ef
```

### 4. Menjalankan API

```bash
dotnet restore
dotnet build
dotnet run
```

API akan berjalan menggunakan URL lokal yang ditampilkan pada terminal.

### 5. Mengakses Swagger

Buka URL API yang ditampilkan di terminal, kemudian tambahkan:

```text
/swagger
```

Swagger digunakan untuk melihat dokumentasi endpoint dan mencoba request API secara langsung.

## Strategi Idempotency

Endpoint Create Order menggunakan header `Idempotency-Key` untuk mencegah pembuatan pesanan duplikat akibat pengiriman request yang sama secara berulang.

Contoh request:

```http
POST /api/Orders
Idempotency-Key: order-request-001
Content-Type: application/json
```

Implementasi menggunakan tabel `IdempotencyKeys` dengan unique constraint pada kolom key.

Alur proses:

1. Sistem memeriksa apakah idempotency key sudah pernah digunakan.
2. Jika key sudah tersedia, sistem mengembalikan pesanan yang sebelumnya dibuat.
3. Jika belum tersedia, sistem memulai database transaction.
4. Sistem melakukan pengurangan stok dan pembuatan pesanan.
5. Idempotency key disimpan bersama proses pembuatan pesanan.
6. Transaction di-commit apabila seluruh proses berhasil.

**Penanganan concurrent request dengan key yang sama:**

Unique constraint pada database memastikan hanya satu request yang berhasil mendaftarkan key tersebut.

Apabila dua request menggunakan key yang sama secara bersamaan, request yang gagal akibat unique constraint akan menangani konflik tersebut dan mengambil data pesanan yang telah dibuat oleh request pertama.

Dengan demikian, sistem mencegah terbentuknya pesanan duplikat meskipun request diterima secara bersamaan.

## Strategi Concurrency Handling

### 1. Pengurangan Stok Produk

Pengurangan stok menggunakan atomic conditional update pada database.

Update hanya dilakukan apabila jumlah stok tersedia masih mencukupi kebutuhan pesanan.

Contoh query:

```sql
UPDATE "Products"
SET "StockQuantity" = "StockQuantity" - @quantity
WHERE "Id" = @productId
  AND "StockQuantity" >= @quantity;
```

Sistem memeriksa jumlah affected rows untuk menentukan apakah pengurangan stok berhasil.

Pendekatan ini mencegah overselling ketika beberapa pesanan mencoba membeli produk yang sama secara bersamaan.

Proses pembuatan pesanan dan pengurangan stok dilakukan dalam database transaction. Apabila terjadi kegagalan, transaction akan di-rollback.

### 2. Perubahan Status Pesanan

Perubahan status menggunakan conditional update berdasarkan status pesanan yang sebelumnya dibaca.

Contoh query:

```sql
UPDATE "Orders"
SET "Status" = @newStatus
WHERE "Id" = @orderId
  AND "Status" = @currentStatus;
```

Apabila tidak ada row yang berhasil diperbarui, berarti status pesanan telah berubah atau tidak lagi sesuai dengan kondisi yang diharapkan.

Sistem kemudian mengembalikan response conflict agar perubahan yang dilakukan administrator lain tidak tertimpa secara diam-diam.

### 3. Database Constraints

Selain validasi pada application layer, database juga digunakan untuk menjaga integritas data melalui constraint:

- Jumlah stok produk tidak boleh negatif.
- Kuantitas item pesanan harus lebih besar dari nol.
- Harga item pesanan tidak boleh negatif.
- Idempotency key harus unik.

## Identifikasi Race Condition Tambahan

Selain concurrency pada pembuatan pesanan dan perubahan status, terdapat beberapa kemungkinan race condition lainnya.

### 1. Pembatalan Pesanan Secara Bersamaan

**Skenario:**

Dua request mencoba membatalkan pesanan yang sama secara bersamaan.

**Risiko:**

Stok produk dapat dikembalikan lebih dari satu kali apabila kedua request berhasil memproses pembatalan.

**Pencegahan:**

Menggunakan conditional status update agar hanya satu request yang berhasil mengubah status pesanan menjadi `Cancelled`.

Pengembalian stok hanya dilakukan oleh request yang berhasil mengubah status, dan seluruh proses dilakukan dalam database transaction.

### 2. Pembatalan Pesanan dan Perubahan Status Secara Bersamaan

**Skenario:**

Satu administrator membatalkan pesanan, sementara administrator lain mencoba memperbarui status pesanan yang sama.

**Risiko:**

Terjadi konflik perubahan status atau pengembalian stok yang tidak sesuai dengan kondisi pesanan.

**Pencegahan:**

Menggunakan conditional status update dan database transaction untuk memastikan hanya operasi yang berhasil melakukan transisi status yang dapat melanjutkan proses terkait.

## Error Handling

API menggunakan format error response yang konsisten dengan informasi:

- `status`
- `message`
- `correlationId`

Contoh response:

```json
{
  "status": 404,
  "message": "Order not found.",
  "correlationId": "example-correlation-id"
}
```

HTTP status code yang digunakan:

| Status Code | Keterangan |
|---|---|
| 200 | Request berhasil diproses |
| 201 | Resource berhasil dibuat |
| 400 | Request tidak valid atau gagal validasi |
| 404 | Resource tidak ditemukan |
| 409 | Terjadi konflik business rule atau concurrency |
| 500 | Terjadi kesalahan internal server |

## Logging dan Correlation ID

Aplikasi menggunakan structured logging melalui `ILogger` dari ASP.NET Core.

Setiap request memiliki correlation ID yang dapat berasal dari header `X-Correlation-ID` atau dibuat secara otomatis oleh middleware apabila header tidak tersedia.

Correlation ID digunakan untuk:

- Ditampilkan pada response header.
- Dimasukkan ke dalam logging scope.
- Disertakan dalam error response.

Pendekatan ini membantu proses tracing request dan mempermudah investigasi ketika terjadi error.

## Testing

Project menyediakan automated test menggunakan xUnit untuk memvalidasi business logic dan perilaku aplikasi.

Untuk menjalankan seluruh automated test:

```bash
dotnet test
```

Test mencakup validasi fitur aplikasi serta skenario concurrency, termasuk dua request yang mencoba memperbarui status pesanan secara bersamaan.

Selain automated test, pengujian concurrent request juga dapat dilakukan secara manual melalui HTTP request ke API.

## Database

PostgreSQL dipilih sebagai database utama karena mendukung:

- ACID-compliant transaction.
- Atomic conditional update.
- Unique constraint dan check constraint.
- Concurrency control.
- Integrasi dengan Entity Framework Core melalui Npgsql.

Pengelolaan struktur database menggunakan pendekatan Entity Framework Core Code First Migrations.

## Catatan

- Pastikan konfigurasi database sudah sesuai sebelum menjalankan aplikasi.
- Jalankan database migration sebelum melakukan pengujian endpoint.
- Gunakan database terpisah untuk automated testing.
- Jangan menyimpan credential atau konfigurasi rahasia di repository Git.
