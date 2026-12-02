import { Component, computed, effect, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { LucideAngularModule, Pencil, Plus, Search, UserRound } from 'lucide-angular';
import { Api, ApiError } from '../../core/api';
import { Outlet } from '../../core/outlet';
import { Auth } from '../../core/auth';
import { Klinik } from '../../core/klinik';
import { KunjunganApi, Pasien } from '../../core/model';
import { PENJAMIN } from '../../data/portal';
import { Kosong, PageHeader } from '../../shared/ui';

const KOSONG = {
  nama: '', nik: '', tglLahir: '', hp: '',
  // Data tambahan (opsional, sementara sampai klinik menentukan kolom wajib)
  jk: '', alamat: '', noBpjs: '', keluargaNama: '', keluargaHp: '', ihs: '',
};
const RUJUKAN_KOSONG = { aktif: false, asal: '', nomor: '' };

interface HasilCekBpjs { aktif: boolean; status: string; noKartu: string | null; kelas: string | null; jenisPeserta: string | null; faskesTingkat1: string | null; catatan: string }
interface HasilPeriksaNik { formatBenar: boolean; jenisKelamin: string | null; peringatan: string[] }

import { RujukanPendaftaran } from '../../shared/rujukan';
import { SuratPendaftaran } from '../../shared/surat-keterangan';
@Component({
  selector: 'app-pendaftaran',
  imports: [FormsModule, RouterLink, LucideAngularModule, PageHeader, Kosong, RujukanPendaftaran, SuratPendaftaran],
  templateUrl: './pendaftaran.html',
})
export class Pendaftaran {
  protected readonly klinik = inject(Klinik);
  private readonly api = inject(Api);
  protected readonly outlet = inject(Outlet);
  /** Kepala klinik membuka halaman ini hanya untuk memantau: isian dan tombol dinonaktifkan. */
  protected readonly lihat = computed(() => this.auth.hanyaLihat('Pendaftaran'));
  private readonly auth = inject(Auth);
  protected readonly ikon = { Pencil, Plus, Search, UserRound };
  protected readonly daftarPenjamin = PENJAMIN;

  protected readonly cari = signal('');
  protected readonly hasil = signal<Pasien[]>([]);
  protected readonly memuat = signal(true);
  protected readonly galatCari = signal('');
  protected readonly pilih = signal<Pasien | null>(null);
  protected readonly baru = signal(false);
  /** Mode ubah data pasien yang sedang dipilih (form yang sama dengan pasien baru, tanpa data kunjungan). */
  protected readonly ubah = signal(false);
  protected readonly menyimpan = signal(false);
  /** Pasien darurat IGD yang NIK/HP-nya belum diisi: pengingat untuk dilengkapi petugas pendaftaran. */
  protected readonly belumLengkap = signal<Pasien[]>([]);
  // Gabung data: pasien darurat IGD ternyata pasien lama -> cari pasien lamanya, lalu pindahkan riwayat ke sana.
  protected readonly cariLama = signal('');
  protected readonly hasilLama = signal<Pasien[]>([]);
  protected readonly menggabung = signal(false);
  protected dataBaru = { ...KOSONG };
  protected readonly galat = signal<Record<string, string>>({});
  protected readonly poliPilihan = signal<number | null>(null);
  protected readonly dokterPilihan = signal<number | null>(null);
  protected penjamin = 'Umum';
  protected keluhan = '';
  protected readonly bukti = signal<KunjunganApi | null>(null);
  protected readonly mengirim = signal(false);

  // ---- Fitur tambahan (opsional, SIMULASI: tidak pernah memblokir pendaftaran) ----
  protected readonly dataTambahan = signal(false);
  protected readonly cekNik = signal<HasilPeriksaNik | null>(null);
  protected noKartuBpjs = '';
  protected readonly cekBpjs = signal<HasilCekBpjs | null>(null);
  protected readonly memeriksaBpjs = signal(false);
  protected noSep = '';
  protected rujukan = { ...RUJUKAN_KOSONG };
  /** SEP dipakai di FKRTL (Klinik Utama, yang punya rawat inap); Klinik Pratama memakai P-Care. */
  protected readonly bisaSep = computed(() => this.outlet.info().rawatInap);

  protected readonly poliAktif = computed(() => this.klinik.poli().filter((p) => p.aktif));
  protected readonly poliId = computed(() => this.poliPilihan() ?? this.poliAktif()[0]?.id ?? null);
  /** Pasien di loket dilayani hari ini, jadi hanya dokter poli itu yang praktik hari ini yang bisa dipilih. */
  protected readonly dokterPoli = computed(() =>
    this.klinik.dokter().filter((d) => d.poliId === this.poliId() && d.hari.includes(new Date().getDay())));
  protected readonly dokterId = computed(() => {
    const pilihan = this.dokterPilihan();
    return this.dokterPoli().some((d) => d.id === pilihan) ? pilihan : this.dokterPoli()[0]?.id ?? null;
  });

  constructor() {
    this.muatBelumLengkap();
    // Cari pasien 250 ms setelah berhenti mengetik.
    effect((onCleanup) => {
      const kata = this.cari().trim();
      let aktif = true;
      const t = setTimeout(() => {
        this.memuat.set(true);
        this.klinik.cariPasien(kata)
          .then((d) => { if (aktif) { this.hasil.set(d); this.galatCari.set(''); } })
          .catch((e) => aktif && this.galatCari.set(e instanceof ApiError ? e.message : 'Pencarian gagal.'))
          .finally(() => aktif && this.memuat.set(false));
      }, 250);
      onCleanup(() => { aktif = false; clearTimeout(t); });
    });

    // Cari calon pasien lama untuk digabung (hanya pasien yang datanya lengkap, bukan pasien itu sendiri).
    effect((onCleanup) => {
      const kata = this.cariLama().trim();
      const sumber = this.pilih();
      if (!this.ubah() || !sumber?.belumLengkap || kata.length < 3) { this.hasilLama.set([]); return; }
      const t = setTimeout(() => this.klinik.cariPasien(kata)
        .then((d) => this.hasilLama.set(d.filter((x) => x.id !== sumber.id && !x.belumLengkap))).catch(() => {}), 250);
      onCleanup(() => clearTimeout(t));
    });
  }

  private muatBelumLengkap() {
    this.api.get<Pasien[]>('/pasien?belumLengkap=true').then((d) => this.belumLengkap.set(d)).catch(() => {});
  }

  /** Dari daftar pengingat: pilih pasien darurat dan langsung buka form ubah data. */
  protected lengkapi(p: Pasien) {
    this.pilihPasien(p);
    this.mulaiUbah();
  }

  protected pasienBaru() {
    // Kalau sebelumnya sedang ubah data, kosongkan form agar data pasien lama tidak terbawa.
    if (this.ubah()) this.batalUbah();
    this.baru.set(true);
    this.pilih.set(null);
    this.resetBpjs();
  }

  protected pilihPasien(p: Pasien) {
    this.pilih.set(p);
    this.baru.set(false);
    this.ubah.set(false);
    this.galat.set({});
    this.resetBpjs();
    this.noKartuBpjs = p.noBpjs ?? '';
  }

  private resetBpjs() {
    this.cekBpjs.set(null);
    this.noSep = '';
    this.noKartuBpjs = this.dataBaru.noBpjs;
  }

  /** Periksa kewajaran NIK (hanya peringatan) dan isi jenis kelamin dari NIK bila belum dipilih. */
  protected async periksaNik() {
    const d = this.dataBaru;
    if (!/^\d{16}$/.test(d.nik)) { this.cekNik.set(null); return; }
    try {
      const h = await this.api.get<HasilPeriksaNik>(`/simulasi/nik/periksa?nik=${d.nik}${d.tglLahir ? '&tanggalLahir=' + d.tglLahir : ''}`);
      this.cekNik.set(h);
      if (!d.jk && h.jenisKelamin) d.jk = h.jenisKelamin;
    } catch { this.cekNik.set(null); }
  }

  protected async cariIhs() {
    try {
      const h = await this.api.post<{ ihsNumber: string }>(`/simulasi/ihs/cari?nik=${this.dataBaru.nik}`, {});
      this.dataBaru.ihs = h.ihsNumber;
    } catch (e) {
      this.klinik.beriTahu(e instanceof ApiError ? e.message : 'Pencarian IHS gagal.', 'error');
    }
  }

  protected async periksaBpjs() {
    this.memeriksaBpjs.set(true);
    this.noSep = '';
    try {
      const nik = this.baru() ? this.dataBaru.nik : this.pilih()?.nik;
      const h = await this.api.post<HasilCekBpjs>('/simulasi/bpjs/cek-peserta', { noKartu: this.noKartuBpjs || null, nik: nik || null });
      this.cekBpjs.set(h);
      if (h.noKartu && !this.noKartuBpjs) this.noKartuBpjs = h.noKartu;
      if (h.noKartu && this.baru() && !this.dataBaru.noBpjs) this.dataBaru.noBpjs = h.noKartu;
    } catch (e) {
      this.klinik.beriTahu(e instanceof ApiError ? e.message : 'Cek kepesertaan gagal.', 'error');
    } finally {
      this.memeriksaBpjs.set(false);
    }
  }

  protected gantiPenjamin() {
    this.cekBpjs.set(null);
    this.noSep = '';
  }

  protected alihkanKeUmum() {
    this.penjamin = 'Umum';
    this.cekBpjs.set(null);
    this.noSep = '';
  }

  protected async buatSep() {
    try {
      const h = await this.api.post<{ noSep: string }>('/simulasi/sep', { noKartu: this.cekBpjs()?.noKartu, poliId: this.poliId() });
      this.noSep = h.noSep;
    } catch (e) {
      this.klinik.beriTahu(e instanceof ApiError ? e.message : 'SEP gagal dibuat.', 'error');
    }
  }

  protected gantiPoli(id: number) {
    this.poliPilihan.set(id);
    this.dokterPilihan.set(null);
  }

  /** Buka form ubah data, terisi data pasien yang dipilih. */
  protected mulaiUbah() {
    const p = this.pilih();
    if (!p) return;
    this.dataBaru = {
      nama: p.nama, nik: p.nik, tglLahir: p.tglLahir, hp: p.hp,
      jk: p.jenisKelamin ?? '', alamat: p.alamat ?? '', noBpjs: p.noBpjs ?? '',
      keluargaNama: p.kontakKeluargaNama ?? '', keluargaHp: p.kontakKeluargaHp ?? '', ihs: p.ihsNumber ?? '',
    };
    this.galat.set({});
    this.cekNik.set(null);
    // Data tambahan langsung terbuka bila sudah ada isinya, supaya petugas melihat semua yang tersimpan.
    this.dataTambahan.set(!!(p.jenisKelamin || p.alamat || p.noBpjs || p.kontakKeluargaNama || p.kontakKeluargaHp || p.ihsNumber));
    this.ubah.set(true);
  }

  protected batalUbah() {
    this.ubah.set(false);
    this.cariLama.set('');
    this.dataBaru = { ...KOSONG };
    this.galat.set({});
    this.cekNik.set(null);
  }

  /** Pindahkan seluruh riwayat pasien darurat ke pasien lama. Tidak bisa dibatalkan, jadi minta konfirmasi dulu. */
  protected async gabungKe(tujuan: Pasien) {
    const sumber = this.pilih();
    if (!sumber) return;
    const yakin = confirm(
      `Gabungkan ${sumber.nama} (${sumber.rm}) ke ${tujuan.nama} (${tujuan.rm})?

` +
      `Semua riwayat IGD, rawat inap, kunjungan, dan informed consent milik ${sumber.rm} dipindah ke ${tujuan.rm}. ` +
      `Nomor ${sumber.rm} tidak dipakai lagi. Langkah ini tidak bisa dibatalkan.`);
    if (!yakin) return;
    this.menggabung.set(true);
    try {
      const h = await this.api.post<{ pasien: Pasien; riwayatDipindah: number; rmLama: string }>(`/pasien/${sumber.id}/gabung`, { keId: tujuan.id });
      this.batalUbah();
      this.pilihPasien(h.pasien);
      this.hasil.update((d) => [h.pasien, ...d.filter((x) => x.id !== sumber.id && x.id !== h.pasien.id)]);
      this.muatBelumLengkap();
      this.klinik.beriTahu(`${h.rmLama} digabung ke ${h.pasien.nama} (${h.pasien.rm}). ${h.riwayatDipindah} riwayat dipindah.`);
    } catch (e) {
      this.klinik.beriTahu(e instanceof ApiError ? e.message : 'Penggabungan gagal.', 'error');
    } finally {
      this.menggabung.set(false);
    }
  }

  /** Form dipakai untuk dua hal: simpan perubahan data pasien, atau daftarkan kunjungan. */
  protected kirim() {
    return this.ubah() ? this.simpanUbah() : this.daftar();
  }

  /** Validasi data pasien (dipakai pasien baru dan ubah data). true = lolos. */
  private dataValid(): boolean {
    const d = this.dataBaru;
    const g: Record<string, string> = {};
    if (d.nama.trim().length < 3) g['nama'] = 'Isi nama lengkap.';
    if (!/^\d{16}$/.test(d.nik)) g['nik'] = 'NIK harus 16 digit.';
    if (!d.tglLahir) g['tglLahir'] = 'Pilih tanggal lahir.';
    if (!/^\d{10,13}$/.test(d.hp)) g['hp'] = 'Nomor HP harus 10 sampai 13 digit.';
    // Kolom tambahan boleh kosong; kalau diisi, formatnya diperiksa.
    if (d.noBpjs && !/^\d{13}$/.test(d.noBpjs)) g['noBpjs'] = 'Nomor kartu BPJS 13 digit.';
    if (d.keluargaHp && !/^\d{10,13}$/.test(d.keluargaHp)) g['keluargaHp'] = 'Nomor HP 10 sampai 13 digit.';
    if (Object.keys(g).some((k) => ['noBpjs', 'keluargaHp'].includes(k))) this.dataTambahan.set(true);
    this.galat.set(g);
    return Object.keys(g).length === 0;
  }

  private isiPasien() {
    const d = this.dataBaru;
    return {
      nama: d.nama.trim(), nik: d.nik, tanggalLahir: d.tglLahir, noHp: d.hp,
      jenisKelamin: d.jk || null, alamat: d.alamat || null, noBpjs: d.noBpjs || null,
      kontakKeluargaNama: d.keluargaNama || null, kontakKeluargaHp: d.keluargaHp || null,
      ihsNumber: d.ihs || null,
    };
  }

  protected async simpanUbah() {
    const p = this.pilih();
    if (!p || !this.dataValid()) return;
    this.menyimpan.set(true);
    try {
      const hasil = await this.klinik.ubahPasien(p.id, this.isiPasien());
      this.pilih.set(hasil);
      this.hasil.update((daftar) => daftar.map((x) => (x.id === hasil.id ? hasil : x)));
      this.noKartuBpjs = hasil.noBpjs ?? '';
      this.batalUbah();
      this.klinik.beriTahu(`Data ${hasil.nama} (${hasil.rm}) tersimpan.`);
      this.muatBelumLengkap();
    } catch (e) {
      if (e instanceof ApiError && e.status === 409) {
        this.galat.set({ nik: e.message });
        // NIK pasien darurat ternyata sudah dimiliki pasien lama: langsung tampilkan pasien itu di kotak gabung.
        if (p.belumLengkap) this.cariLama.set(this.dataBaru.nik);
        return;
      }
      this.klinik.beriTahu(e instanceof ApiError ? e.message : 'Data pasien gagal disimpan.', 'error');
    } finally {
      this.menyimpan.set(false);
    }
  }

  protected async daftar() {
    if (this.baru() && !this.dataValid()) return;

    this.mengirim.set(true);
    try {
      let p = this.pilih();
      if (this.baru()) {
        try {
          p = await this.klinik.tambahPasien(this.isiPasien());
        } catch (e) {
          if (e instanceof ApiError && e.status === 409) { this.galat.set({ nik: e.message }); return; }
          throw e;
        }
      }
      const k = await this.klinik.tambahKunjungan({
        pasienId: p!.id, poliId: this.poliId()!, dokterId: this.dokterId()!, penjamin: this.penjamin, keluhan: this.keluhan,
        asalRujukan: this.rujukan.aktif ? this.rujukan.asal || null : null,
        noRujukan: this.rujukan.aktif ? this.rujukan.nomor || null : null,
        noSep: this.penjamin === 'BPJS Kesehatan' ? this.noSep || null : null,
      });
      this.bukti.set(k);
      this.pilih.set(null);
      this.baru.set(false);
      this.dataBaru = { ...KOSONG };
      this.keluhan = '';
      this.rujukan = { ...RUJUKAN_KOSONG };
      this.dataTambahan.set(false);
      this.cekNik.set(null);
      this.resetBpjs();
      this.galat.set({});
      this.klinik.beriTahu(`Kunjungan terdaftar dengan nomor ${k.tiket}.`);
      this.klinik.cariPasien(this.cari().trim()).then((d) => this.hasil.set(d)).catch(() => {});
    } catch (e) {
      this.klinik.beriTahu(e instanceof ApiError ? e.message : 'Pendaftaran gagal.', 'error');
    } finally {
      this.mengirim.set(false);
    }
  }
}
