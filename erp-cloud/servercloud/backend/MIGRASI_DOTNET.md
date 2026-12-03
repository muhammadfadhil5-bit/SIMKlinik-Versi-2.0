# Migrasi Cloud ERP ke .NET/C#

Node tetap menjadi fallback sampai endpoint .NET setara. Tidak ada push Git pada pekerjaan ini.

| Tahap | Status | Ruang lingkup |
|---|---|---|
| Fondasi | sedang dikerjakan | State kompatibel, keamanan, audit, SignalR, MySQL |
| Identitas | berikutnya | Login, role, permission, 2FA, user |
| Sinkronisasi | berikutnya | status, push, pull, token cabang, realtime |
| Modul ERP | berikutnya | Outlet, HR, inventory, purchasing, finance, akunting, GA, marketing, integrasi, pengaturan |
| Cutover | selesai | .NET menjadi runtime Cloud ERP pada port 5180; Node diarsipkan lokal |

## Runtime aktif

Backend Cloud ERP dijalankan sepenuhnya dengan .NET/C#:

```powershell
..\jalankan-cloud-csharp.ps1
```

Kode Node lama tidak lagi berada pada jalur runtime. Salinannya disimpan di
`legacy-node-archive` hanya sebagai referensi migrasi lokal.
