using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SimFaskes.Api.Auth;
using SimFaskes.Api.Data;
using SimFaskes.Api.Services;

namespace SimFaskes.Api.Controllers;

public record SimpanTambahanRequest(List<ItemTambahanInput>? Items);

/// <summary>
/// Invoice tagihan pasien untuk kasir (rawat jalan, IGD, rawat inap dalam satu antrean): data dokumen invoice, tarif non-medis,
/// dan item non-medis tambahan (Simpan Draft). Pembayaran tetap memakai endpoint bayar masing-masing konteks (dihitung ulang server).
/// </summary>
