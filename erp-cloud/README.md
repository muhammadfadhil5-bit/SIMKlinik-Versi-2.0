# ERP Cloud

Modul ini adalah panel manajemen ERP pusat yang dipakai bersama SimFaskes:

- `servercloud/backend` — API Cloud ERP penuh dalam .NET/C#.
- `servercloud/frontend` — panel admin Angular.
- `database/erpklinik_mysql_schema.sql` — skema MySQL referensi.

## Menjalankan Cloud

Dari folder `erp-cloud/servercloud`:

```powershell
.\jalankan-cloud-csharp.ps1
```

API akan tersedia di `http://localhost:5180`.

## State demo

Repository menyimpan `backend/Data/cloud_state.example.json`, bukan state runtime aktual. Pada startup pertama, API otomatis menyalinnya menjadi `cloud_state.dotnet.json`. File runtime dan backup diabaikan oleh Git agar data operasional serta perubahan lokal tidak ikut terunggah.

## Batas modul

Server lokal/outlet tidak disalin dari ERP lama karena fungsinya sudah dijalankan oleh `../backend/SimFaskes.Api` dan `../frontend-angular` pada proyek SimFaskes. Dengan begitu hanya ada satu implementasi server lokal yang aktif.
