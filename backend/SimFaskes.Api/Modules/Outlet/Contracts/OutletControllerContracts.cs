using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SimFaskes.Api.Auth;
using SimFaskes.Api.Data;
using SimFaskes.Api.Outlet;

namespace SimFaskes.Api.Controllers;

public record TautanOutlet(string Nama, string Url);
public record InfoOutlet(string Mode, string? Kode, string? Nama, string? Jenis, string? ErpId, bool RawatInap, string? CloudUrl, List<TautanOutlet>? Tautan = null);
public record SimulasiRequest(bool Offline);
public record StatusSinkronDto(
    bool ModeOutlet, bool SimulasiOffline, bool TerhubungCloud, int Tertunda, int TerkirimTotal,
    DateTime? TerakhirBerhasil, DateTime? TerakhirCoba, string? Galat, List<string> Log,
    List<KirimanDto> Antrean, int MasterVersion, DateTime? MasterTerakhirTarik, int AkunDariCloud,
    bool RealtimeTersambung = false, DateTime? RealtimeSejak = null, DateTime? RealtimePesanTerakhir = null, string? RealtimeGalat = null,
    int RealtimeSambungUlang = 0, string? TarikGalat = null, bool PakaiToken = false, int TransferMenunggu = 0, int PromoAktif = 0);
public record LogSinkronDto(long Id, DateTime Waktu, string Arah, string Tingkat, string Pesan, string? Detail);
public record KirimanDto(string Jenis, string Ringkasan, decimal NilaiJuta, DateTime DibuatPada, DateTime? TerkirimPada);

// Info server lokal untuk frontend (menu mana yang tampil) dan halaman Sinkronisasi di panel outlet.
