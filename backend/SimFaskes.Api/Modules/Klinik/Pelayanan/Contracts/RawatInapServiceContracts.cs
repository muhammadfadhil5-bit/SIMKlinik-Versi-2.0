using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SimFaskes.Api.Auth;
using SimFaskes.Api.Data;

namespace SimFaskes.Api.Services;

public record AdmisiRequest(int PasienId, int KamarId, int? DokterId, string Penjamin, string AsalMasuk, string DiagnosisMasuk, int? KunjunganIgdId = null,
    int? KunjunganRawatJalanId = null, int? PenjaminPasienId = null);

/// <summary>
/// Rawat inap (versi dasar): admisi ke kamar & bed kosong → CPPT dan visite dokter → pindah kamar → pulang (rincian biaya) → bayar di kasir.
/// Bed dianggap terisi selama status DIRAWAT. Setiap kamar yang ditempati dicatat sebagai segmen (tarif disalin saat masuk kamar);
/// biaya kamar = jumlah hari tiap segmen (sensus tengah malam) × tarif segmen itu. Lihat TagihanLayanan.HitungKamar.
/// </summary>
