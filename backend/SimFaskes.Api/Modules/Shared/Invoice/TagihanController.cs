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
[ApiController]
[Route("api/tagihan")]
[Authorize(Roles = $"{Roles.Kasir},{Roles.KepalaKlinik}")]
public class TagihanController(AppDbContext db, InvoiceTagihanService invoice) : ControllerBase
{
    private int FacilityId => User.GetFacilityId();

    // GET /api/tagihan/antrean  -> tagihan menunggu dibayar (RJ di kasir, IGD menunggu bayar, rawat inap menunggu pelunasan)
    [HttpGet("antrean")]
    public Task<List<AntreanTagihanDto>> Antrean() => invoice.AntreanAsync(FacilityId);

    // GET /api/tagihan/tarif-non-medis  -> tarif kategori Administrasi dari Master Tarif pusat
    [HttpGet("tarif-non-medis")]
    public Task<List<TarifNonMedisDto>> TarifNonMedis() => invoice.TarifNonMedisAsync(FacilityId);

    // GET /api/tagihan/RJ/12  -> invoice (editor kasir & cetak A4)
    [HttpGet("{konteks}/{refId:int}")]
    public async Task<ActionResult<InvoiceDto>> Invoice(string konteks, int refId)
    {
        try { return await invoice.InvoiceAsync(FacilityId, konteks, refId); }
        catch (AturanException e) { return StatusCode(e.KodeHttp, e.Message); }
    }

    // PUT /api/tagihan/RJ/12/tambahan  -> simpan item non-medis (Simpan Draft); harga dari master, selalu dibayar pasien
    [HttpPut("{konteks}/{refId:int}/tambahan")]
    [Authorize(Roles = Roles.Kasir)]
    public async Task<ActionResult<InvoiceDto>> SimpanTambahan(string konteks, int refId, SimpanTambahanRequest input)
    {
        try
        {
            var (lama, baru, nomor) = await invoice.SimpanTambahanAsync(FacilityId, konteks, refId, input.Items ?? [], User.GetUserId());
            if (lama != baru)
            {
                Audit.Catat(db, User, "Kasir", $"Tagihan {nomor}", "Item non-medis", lama, baru, "Simpan draft tagihan", konteks, refId);
                await db.SaveChangesAsync();
            }
            return await invoice.InvoiceAsync(FacilityId, konteks, refId);
        }
        catch (AturanException e) { return StatusCode(e.KodeHttp, e.Message); }
    }
}
