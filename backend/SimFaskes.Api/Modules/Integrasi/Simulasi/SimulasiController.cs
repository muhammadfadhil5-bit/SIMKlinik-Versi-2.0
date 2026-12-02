using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SimFaskes.Api.Auth;

namespace SimFaskes.Api.Controllers;

public record CekBpjsRequest(string? NoKartu, string? Nik);
public record HasilCekBpjs(bool Aktif, string Status, string? NoKartu, string? Kelas, string? JenisPeserta, string? FaskesTingkat1, string Catatan);
public record HasilPeriksaNik(bool FormatBenar, string? JenisKelamin, List<string> Peringatan);
public record HasilIhs(string IhsNumber, string Catatan);
public record BuatSepRequest(string? NoKartu, int PoliId);
public record HasilSep(string NoSep, string Catatan);

/// <summary>
/// Fitur pendaftaran versi SIMULASI (sementara, sampai bridging asli BPJS VClaim/P-Care dan SATUSEHAT tersedia).
/// Semua jawaban dibuat dari aturan tetap, tidak menghubungi server BPJS/Kemenkes, dan TIDAK PERNAH memblokir pendaftaran:
/// hasilnya hanya membantu petugas memutuskan.
/// </summary>
[ApiController]
[Route("api/simulasi")]
[Authorize(Roles = $"{Roles.Pendaftaran},{Roles.KepalaKlinik}")]
public class SimulasiController : ControllerBase
{
    private const string Catatan = "SIMULASI: belum terhubung ke server BPJS/SATUSEHAT.";

    /// <summary>Angka tetap dari teks (hasil sama setiap dipanggil untuk input yang sama).</summary>
    private static ulong Sidik(string teks) => BitConverter.ToUInt64(SHA256.HashData(Encoding.UTF8.GetBytes(teks)), 0);

    // POST /api/simulasi/bpjs/cek-peserta  -> cek kepesertaan BPJS dari nomor kartu (13 digit) atau NIK (16 digit)
    // Aturan simulasi: nomor yang berakhiran 0 dianggap TIDAK AKTIF (menunggak iuran), supaya alur "alihkan ke Umum" bisa dicoba.
    [HttpPost("bpjs/cek-peserta")]
    public ActionResult<HasilCekBpjs> CekPeserta(CekBpjsRequest input)
    {
        var nomor = (input.NoKartu ?? "").Trim();
        var nik = (input.Nik ?? "").Trim();
        if (!System.Text.RegularExpressions.Regex.IsMatch(nomor, @"^\d{13}$"))
        {
            if (!System.Text.RegularExpressions.Regex.IsMatch(nik, @"^\d{16}$"))
                return BadRequest("Isi nomor kartu BPJS (13 digit) atau NIK (16 digit).");
            nomor = "000" + (Sidik(nik) % 10_000_000_000UL).ToString("D10"); // nomor kartu "ditemukan" dari NIK
        }

        if (nomor.EndsWith('0'))
            return new HasilCekBpjs(false, "TIDAK AKTIF (menunggak iuran)", nomor, null, null, null, Catatan);

        var s = Sidik(nomor);
        string[] jenis = ["PBI APBN", "PBI APBD", "Pekerja Penerima Upah", "Pekerja Bukan Penerima Upah"];
        string[] faskes = ["Klinik Pratama", "Puskesmas Ciracas", "Klinik Utama"];
        return new HasilCekBpjs(true, "AKTIF", nomor, $"Kelas {s % 3 + 1}", jenis[s % 4], faskes[(s / 7) % 3], Catatan);
    }

    // GET /api/simulasi/nik/periksa?nik=...&tanggalLahir=2001-05-17  -> periksa kewajaran NIK (hanya peringatan)
    // Struktur NIK: 2 digit provinsi, 2 kab/kota, 2 kecamatan, 6 digit tanggal lahir (DDMMYY, perempuan DD+40), 4 nomor urut.
    [HttpGet("nik/periksa")]
    public HasilPeriksaNik PeriksaNik([FromQuery] string? nik, [FromQuery] DateOnly? tanggalLahir)
    {
        var peringatan = new List<string>();
        nik = (nik ?? "").Trim();
        if (!System.Text.RegularExpressions.Regex.IsMatch(nik, @"^\d{16}$"))
            return new HasilPeriksaNik(false, null, ["NIK harus 16 digit angka."]);

        var provinsi = int.Parse(nik[..2]);
        if (provinsi < 11 || provinsi > 96) peringatan.Add($"Kode provinsi {nik[..2]} tidak dikenal.");

        var hari = int.Parse(nik.Substring(6, 2));
        var bulan = int.Parse(nik.Substring(8, 2));
        var tahun2 = int.Parse(nik.Substring(10, 2));
        string? jk = hari > 40 ? "P" : "L";
        if (hari > 40) hari -= 40;
        if (hari < 1 || hari > 31 || bulan < 1 || bulan > 12)
        {
            peringatan.Add("Bagian tanggal lahir di NIK tidak wajar.");
            jk = null;
        }
        else if (tanggalLahir is { } tl && (tl.Day != hari || tl.Month != bulan || tl.Year % 100 != tahun2))
        {
            peringatan.Add($"Tanggal lahir di NIK ({hari:D2}-{bulan:D2}-{tahun2:D2}) berbeda dengan tanggal lahir yang diisi. Periksa lagi KTP pasien.");
        }
        if (nik.EndsWith("0000")) peringatan.Add("Nomor urut NIK 0000 tidak wajar.");
        return new HasilPeriksaNik(true, jk, peringatan);
    }

    // POST /api/simulasi/ihs/cari?nik=...  -> cari nomor pasien SATUSEHAT (IHS) dari NIK
    [HttpPost("ihs/cari")]
    public async Task<ActionResult<HasilIhs>> CariIhs([FromQuery] string? nik, [FromServices] Services.SatuSehatClient satuSehat)
    {
        if (!System.Text.RegularExpressions.Regex.IsMatch(nik ?? "", @"^\d{16}$")) return BadRequest("NIK harus 16 digit angka.");
        // Bridging SATUSEHAT sudah diatur untuk cabang ini: cari IHS asli (hanya membaca). Belum diatur: tetap simulasi.
        if (satuSehat.Opsi.Terpasang)
        {
            try
            {
                var h = await satuSehat.CariDariNikAsync("Patient", nik!);
                return h is { } x ? new HasilIhs(x.Id, $"SATUSEHAT {satuSehat.Opsi.Lingkungan}{(x.Nama is null ? "" : " · " + x.Nama)}")
                    : NotFound("Pasien dengan NIK ini belum terdaftar di SATUSEHAT.");
            }
            catch (Services.AturanException e) { return StatusCode(e.KodeHttp, e.Message); }
        }
        return new HasilIhs("P" + (Sidik("ihs:" + nik) % 100_000_000_000UL).ToString("D11"), Catatan);
    }

    // POST /api/simulasi/sep  -> nomor SEP (Surat Eligibilitas Peserta) untuk pasien BPJS
    [HttpPost("sep")]
    public ActionResult<HasilSep> BuatSep(BuatSepRequest input)
    {
        if (!System.Text.RegularExpressions.Regex.IsMatch(input.NoKartu ?? "", @"^\d{13}$"))
            return BadRequest("Cek kepesertaan BPJS dulu (nomor kartu 13 digit).");
        // Format mirip SEP: kode PPK (8) + tahun/bulan + jenis (V = rawat jalan) + nomor urut.
        var urut = (Sidik($"{input.NoKartu}:{input.PoliId}:{DateTime.Now:yyyyMMddHHmmss}") % 1_000_000UL).ToString("D6");
        return new HasilSep($"0112R015{DateTime.Now:yyMM}V{urut}", Catatan);
    }
}
