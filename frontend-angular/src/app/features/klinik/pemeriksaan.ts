import { Component, effect, OnInit, computed, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { LucideAngularModule, Plus, Trash2 } from 'lucide-angular';
import { Api, ApiError } from '../../core/api';
import { cocokAlergi } from '../../core/alergi';
import { Auth } from '../../core/auth';
import { Klinik } from '../../core/klinik';
import { Kamar } from '../../core/layanan';
import { ItemResep, ItemTindakan, Kunjungan, Racikan, ResumeMedis, Soap, SuratDokter, punyaAlergi } from '../../core/model';
import { Outlet } from '../../core/outlet';
import { ICD10, kodeIcdDari, labelIcd } from '../../data/icd10';
import { FormInformedConsent, RiwayatBerobat } from '../../shared/rekam-medis';
import { DaftarPasien, InfoPasien, Kosong, PageHeader } from '../../shared/ui';

type JenisSurat = 'sakit' | 'sehat' | 'rujukan';

import { TindakanLayanan } from '../../shared/tindakan-layanan';
import { RujukanDokter } from '../../shared/rujukan';
import { LABEL_RUJUKAN } from '../../shared/rujukan';
import { SuratKeterangan } from '../../shared/surat-keterangan';
import { PilihPenjamin, PilihanPenjamin } from '../../shared/pilih-penjamin';
@Component({
  selector: 'app-form-periksa',
  imports: [FormsModule, LucideAngularModule, InfoPasien, RiwayatBerobat, FormInformedConsent, TindakanLayanan, RujukanDokter, PilihPenjamin],
  templateUrl: './pemeriksaan.html',
})
export class FormPeriksa implements OnInit {
  readonly k = input.required<Kunjungan>();
  protected readonly klinik = inject(Klinik);
  private readonly api = inject(Api);
  private readonly router = inject(Router);
  protected readonly outlet = inject(Outlet);
  private readonly auth = inject(Auth);
  /** Kepala klinik membuka halaman ini hanya untuk memantau: isian dan tombol dinonaktifkan. */
  protected readonly lihat = computed(() => this.auth.hanyaLihat('Dokter'));

  protected readonly ikon = { Plus, Trash2 };
  protected readonly icd10 = ICD10;
  protected readonly labelIcd = labelIcd;
  protected readonly pemeriksaanLab = this.klinik.lab;

  protected soap: Soap = { subjektif: '', objektif: '', asesmen: '', rencana: '' };
  // Diagnosis: satu diagnosis utama (wajib) + diagnosis tambahan, semuanya kode ICD-10.
  protected diagnosisTeks = '';
  protected readonly diagnosisTambahan = signal<string[]>([]);
  protected tambahanTeks = '';
  /** Resume medis (opsional): ringkasan, instruksi untuk pasien, jadwal kontrol. */
  protected resume: ResumeMedis = { ringkasan: '', instruksi: '', kontrol: '' };
  protected readonly resep = signal<ItemResep[]>([]);
  protected readonly lab = signal<number[]>([]);
  protected item = { obatId: 0, jumlah: 10, aturan: '3 x 1 sesudah makan' };
  protected readonly galat = signal('');

  // Tindakan medis yang masuk tagihan kasir.
  protected readonly tindakan = signal<ItemTindakan[]>([]);
  protected pilihTindakan = { id: 0, jumlah: 1 };

  // Racikan: beberapa obat digabung menjadi puyer/kapsul. Jumlah komponen = total untuk seluruh racikan.
  protected readonly modeRacikan = signal(false);
  protected rac = { bentuk: 'puyer' as Racikan['bentuk'], bungkus: 10, aturan: '3 x 1 bungkus sesudah makan' };
  protected readonly komponen = signal<Racikan['komponen']>([]);
  protected kompItem = { obatId: 0, jumlah: 1 };

  // Surat (dicetak dari sini). Isian disimpan di detail kunjungan supaya bisa dicetak ulang.
  protected readonly suratBuka = signal<JenisSurat | null>(null);
  protected sakit = { mulai: '', hari: 2, catatan: '' };
  protected sehat = { keperluan: '', hasil: 'SEHAT' as 'SEHAT' | 'TIDAK_SEHAT', catatan: '' };
  protected rujukan = { tujuan: '', spesialis: '', alasan: '', kondisi: '' };

  // Rawat inap langsung dari poli (hanya outlet yang punya rawat inap).
  protected readonly kamar = signal<Kamar[]>([]);
  protected kamarId: number | null = null;
  protected penjaminRi: PilihanPenjamin | null = null;
  protected readonly bukaRawatInap = signal(false);
  protected readonly proses = signal(false);

  protected readonly hasilLab = computed(() => this.k().labOrders.filter((l) => l.valid));
  /** Hasil lab lama yang diperiksa ulang (retest). */
  protected readonly riwayatLab = signal<{ pemeriksaanLabId: number; hasilLama: string; alasan: string; oleh: string }[]>([]);
  private readonly muatRiwayatLab = effect(() => {
    const id = this.k().id, n = this.k().labOrders.reduce((a, l) => a + (l.periksaUlang ?? 0), 0);
    if (!n) { this.riwayatLab.set([]); return; }
    this.api.get<{ pemeriksaanLabId: number; hasilLama: string; alasan: string; oleh: string }[]>(`/pelayanan/${id}/lab/riwayat`)
      .then((r) => this.riwayatLab.set(r)).catch(() => this.riwayatLab.set([]));
  });
  protected riwayatDari(labId: number) { return this.riwayatLab().filter((r) => r.pemeriksaanLabId === labId); }

  /** Retest tanpa biaya: hasil lama disimpan, pasien kembali ke antrean laboratorium. */
  protected async periksaUlang(labId: number, nama: string) {
    const alasan = prompt(`Alasan periksa ulang ${nama} (mis. hasil tidak sesuai klinis):`);
    if (!alasan?.trim()) return;
    this.galat.set('');
    try {
      await this.api.post(`/pelayanan/${this.k().id}/lab/${labId}/periksa-ulang`, { alasan });
      await this.klinik.muatKunjungan();
      this.klinik.beriTahu(`${nama} diperiksa ulang. Pasien dikirim kembali ke laboratorium.`);
    } catch (e) { this.galat.set(e instanceof ApiError ? e.message : 'Gagal meminta periksa ulang.'); }
  }
  protected readonly punyaAlergi = punyaAlergi;
  protected readonly vital = computed(() => {
    const v = this.k().vital;
    if (!v) return [];
    const daftar = [['Tensi', v.tensi], ['Nadi', v.nadi], ['Suhu', `${v.suhu} °C`], ['Berat', `${v.berat} kg`]];
    // Kolom tambahan hanya tampil bila diisi perawat (kunjungan lama tidak punya).
    if (v.tinggi) daftar.push(['Tinggi', `${v.tinggi} cm`]);
    if (v.imt) daftar.push(['IMT', v.imt]);
    if (v.napas) daftar.push(['Napas', `${v.napas} x/mnt`]);
    if (v.spo2) daftar.push(['SpO2', `${v.spo2} %`]);
    if (v.nyeri) daftar.push(['Nyeri', `${v.nyeri}/10`]);
    daftar.push(['Alergi', this.k().alergi || v.alergi]);
    return daftar;
  });

  ngOnInit() {
    const k = this.k();
    this.soap = k.soap ? { ...k.soap } : { subjektif: k.keluhan, objektif: '', asesmen: '', rencana: '' };
    this.diagnosisTeks = k.diagnosis ? labelIcd(k.diagnosis) : '';
    this.diagnosisTambahan.set(k.diagnosisTambahan ?? []);
    this.resume = k.resume ? { ...k.resume } : { ringkasan: '', instruksi: '', kontrol: '' };
    this.resep.set(k.resep);
    this.tindakan.set(k.tindakan ?? []);
    this.item.obatId = this.klinik.obat()[0]?.id ?? 0;
    this.kompItem.obatId = this.klinik.obat()[0]?.id ?? 0;
    this.pilihTindakan.id = this.klinik.tindakan()[0]?.id ?? 0;
    const s = k.surat;
    this.sakit = s?.sakit ? { ...s.sakit } : { mulai: k.tanggal, hari: 2, catatan: '' };
    if (s?.sehat) this.sehat = { ...s.sehat };
    if (s?.rujukan) this.rujukan = { ...s.rujukan };
    this.muatSuratKeterangan();
    this.api.get<{ id: number; namaAsal: string; namaBaru: string; jumlah: number; alasan: string; olehNama: string; waktu: string }[]>(`/kasir/resep/${k.id}/substitusi`)
      .then((d) => this.substitusi.set(d)).catch(() => {});
    if (this.outlet.info().rawatInap) this.api.get<Kamar[]>('/rawat-inap/kamar').then((d) => this.kamar.set(d)).catch(() => {});
  }

  /** Kode ICD-10 diagnosis utama dari isian (null bila belum dipilih dari daftar). */
  protected diagnosis() { return kodeIcdDari(this.diagnosisTeks); }
  /** Diagnosis utama sebagai teks (kode · nama) untuk rujukan. */
  protected labelDiagnosis() {
    const d = this.diagnosis();
    if (!d) return '';
    return [d, ...this.diagnosisTambahan()].map((x) => labelIcd(x)).join('; ').slice(0, 200);
  }

  protected tambahDiagnosis() {
    const kode = kodeIcdDari(this.tambahanTeks);
    if (!kode) return this.galat.set('Pilih diagnosis tambahan dari daftar ICD-10.');
    if (kode === this.diagnosis() || this.diagnosisTambahan().includes(kode)) return this.galat.set('Diagnosis itu sudah dicatat.');
    this.galat.set('');
    this.diagnosisTambahan.update((d) => [...d, kode]);
    this.tambahanTeks = '';
  }

  protected hapusDiagnosis(kode: string) { this.diagnosisTambahan.update((d) => d.filter((x) => x !== kode)); }

  protected tambahTindakan() {
    const t = this.klinik.tindakan().find((x) => x.id === Number(this.pilihTindakan.id));
    const jumlah = Math.max(1, Math.floor(Number(this.pilihTindakan.jumlah) || 1));
    if (!t) return;
    this.galat.set('');
    this.tindakan.update((d) => [...d.filter((x) => x.id !== t.id), { id: t.id, kode: t.kode, nama: t.nama, harga: t.harga, jumlah }]);
    this.pilihTindakan.jumlah = 1;
  }

  protected hapusTindakan(id: number) { this.tindakan.update((d) => d.filter((x) => x.id !== id)); }

  /**
   * Cek alergi pasien terhadap obat. Bila cocok, dokter harus mengonfirmasi.
   * Mengembalikan: null = boleh tanpa catatan, string = boleh dengan catatan alergi, false = batal.
   */
  private izinAlergi(namaObat: string): string | null | false {
    const cocok = cocokAlergi(this.k().alergi, namaObat);
    if (!cocok) return null;
    const lanjut = confirm(`PERINGATAN ALERGI\n\nPasien tercatat alergi: ${this.k().alergi}\n${namaObat} cocok dengan alergi "${cocok}".\n\nTetap resepkan obat ini?`);
    return lanjut ? `Alergi ${cocok}, tetap diresepkan dokter` : false;
  }

  protected tambahObat() {
    const o = this.klinik.obat().find((x) => x.id === Number(this.item.obatId));
    const jumlah = Number(this.item.jumlah);
    if (!o) return;
    if (!jumlah || jumlah < 1) return this.galat.set('Jumlah obat minimal 1.');
    if (jumlah > o.stok) return this.galat.set(`Stok ${o.nama} hanya ${o.stok}.`);
    const alergi = this.izinAlergi(o.nama);
    if (alergi === false) return this.galat.set(`${o.nama} tidak jadi diresepkan karena alergi.`);
    this.galat.set('');
    const baru: ItemResep = { obatId: o.id, nama: o.nama, jumlah, aturan: this.item.aturan, harga: o.harga };
    if (alergi) baru.peringatanAlergi = alergi;
    this.resep.update((r) => [...r.filter((x) => x.obatId !== o.id), baru]);
  }

  protected hapusObat(obatId: number) {
    this.resep.update((r) => r.filter((x) => x.obatId !== obatId));
  }

  protected tambahKomponen() {
    const o = this.klinik.obat().find((x) => x.id === Number(this.kompItem.obatId));
    const jumlah = Math.floor(Number(this.kompItem.jumlah));
    if (!o) return;
    if (!jumlah || jumlah < 1) return this.galat.set('Jumlah obat racikan minimal 1 (total untuk seluruh racikan).');
    this.galat.set('');
    this.komponen.update((d) => [...d.filter((x) => x.obatId !== o.id), { obatId: o.id, nama: o.nama, jumlah }]);
    this.kompItem.jumlah = 1;
  }

  protected hapusKomponen(obatId: number) { this.komponen.update((d) => d.filter((x) => x.obatId !== obatId)); }

  /** Simpan racikan sebagai satu baris resep. Harga per bungkus = total harga komponen / jumlah bungkus. */
  protected simpanRacikan() {
    const komp = this.komponen();
    const bungkus = Math.floor(Number(this.rac.bungkus));
    if (!komp.length) return this.galat.set('Tambahkan minimal satu obat ke racikan.');
    if (!bungkus || bungkus < 1) return this.galat.set('Jumlah bungkus/kapsul minimal 1.');
    let total = 0;
    const catatan: string[] = [];
    for (const c of komp) {
      const o = this.klinik.obat().find((x) => x.id === c.obatId);
      if (!o) return this.galat.set(`${c.nama} tidak ada di daftar obat.`);
      const dipakai = c.jumlah + this.jumlahDiResep(o.id);
      if (dipakai > o.stok) return this.galat.set(`Stok ${o.nama} hanya ${o.stok}.`);
      const alergi = this.izinAlergi(o.nama);
      if (alergi === false) return this.galat.set(`Racikan dibatalkan karena alergi ${o.nama}.`);
      if (alergi) catatan.push(alergi);
      total += o.harga * c.jumlah;
    }
    const nomor = this.resep().filter((r) => r.racikan).length + 1;
    const obatId = Math.min(0, ...this.resep().map((r) => r.obatId)) - 1;
    const baru: ItemResep = {
      obatId, jumlah: bungkus, aturan: this.rac.aturan, harga: Math.round(total / bungkus),
      nama: `Racikan ${nomor} (${this.rac.bentuk}): ${komp.map((c) => `${c.nama} ${c.jumlah}`).join(' + ')}`,
      racikan: { bentuk: this.rac.bentuk, komponen: komp },
    };
    if (catatan.length) baru.peringatanAlergi = catatan.join('; ');
    this.galat.set('');
    this.resep.update((r) => [...r, baru]);
    this.komponen.set([]);
    this.modeRacikan.set(false);
  }

  /** Jumlah obat ini yang sudah ada di resep (biasa + racikan), untuk cek stok. */
  private jumlahDiResep(obatId: number) {
    return this.resep().reduce((a, r) => a + (r.racikan
      ? r.racikan.komponen.filter((c) => c.obatId === obatId).reduce((b, c) => b + c.jumlah, 0)
      : r.obatId === obatId ? r.jumlah : 0), 0);
  }

  protected centangLab(id: number, dipilih: boolean) {
    this.lab.update((x) => (dipilih ? [...x, id] : x.filter((y) => y !== id)));
  }

  /** Semua isian dokter yang disimpan ke detail kunjungan. */
  private isian() {
    return {
      soap: this.soap, diagnosis: this.diagnosis(), diagnosisTambahan: this.diagnosisTambahan(),
      resep: this.resep(), tindakan: this.tindakan(),
    };
  }

  protected kirimLab() {
    if (!this.lab().length) return this.galat.set('Pilih minimal satu pemeriksaan.');
    const k = this.k();
    const baru = this.klinik.lab().filter((l) => this.lab().includes(l.id))
      .map((l) => ({ id: l.id, nama: l.nama, harga: l.harga, rujukan: l.rujukan ?? '', hasil: '', valid: false }));
    this.klinik.pindahStatus(k.id, 'SUPPORTING_SERVICE', { ...this.isian(), labOrders: [...k.labOrders, ...baru] },
      `${k.tiket} dikirim ke laboratorium.`);
  }

  private wajibDiagnosis() {
    if (!this.soap.asesmen.trim() || !this.diagnosis()) {
      this.galat.set('Isi asesmen dan pilih diagnosis utama dari daftar ICD-10.');
      return false;
    }
    return true;
  }

  private resumeTerisi() {
    return this.resume.ringkasan.trim() || this.resume.instruksi.trim() || this.resume.kontrol.trim() ? this.resume : null;
  }

  protected selesai() {
    if (!this.wajibDiagnosis()) return;
    const k = this.k();
    this.klinik.pindahStatus(k.id, 'BILLING', { ...this.isian(), resume: this.resumeTerisi() },
      `${k.tiket} selesai diperiksa, lanjut ke kasir.`);
  }

  /** Obat yang diganti kasir dengan obat setara (dokter melihat perubahannya). */
  protected readonly substitusi = signal<{ id: number; namaAsal: string; namaBaru: string; jumlah: number; alasan: string; olehNama: string; waktu: string }[]>([]);
  protected jamSub(iso: string) { return new Date(iso).toLocaleString('id-ID', { day: '2-digit', month: 'short', hour: '2-digit', minute: '2-digit' }); }

  /** Surat sakit / sehat yang sudah diajukan ke pendaftaran untuk kunjungan ini (status dicetak / dikembalikan). */
  protected readonly suratKeterangan = signal<SuratKeterangan[]>([]);
  protected suratJenis(jenis: 'SAKIT' | 'SEHAT') { return this.suratKeterangan().find((s) => s.jenis === jenis) ?? null; }
  protected readonly labelSurat = LABEL_RUJUKAN;
  private muatSuratKeterangan() {
    this.api.get<SuratKeterangan[]>(`/surat-keterangan/kunjungan/${this.k().id}`).then((d) => this.suratKeterangan.set(d)).catch(() => {});
  }

  /**
   * Surat sakit / sehat diajukan ke pendaftaran (pasien dipanggil lalu surat dicetak di sana), tidak dicetak sendiri oleh dokter.
   * Isian juga disimpan di detail kunjungan supaya terisi lagi saat halaman dibuka ulang.
   */
  protected async ajukanSurat(jenis: 'sakit' | 'sehat') {
    const k = this.k();
    const surat: SuratDokter = { ...(k.surat ?? {}) };
    let body: Record<string, unknown>;
    if (jenis === 'sakit') {
      if (!this.sakit.mulai || !(Number(this.sakit.hari) >= 1)) return this.galat.set('Isi tanggal mulai dan lama istirahat (hari).');
      surat.sakit = { ...this.sakit, hari: Math.floor(Number(this.sakit.hari)) };
      body = { jenis: 'SAKIT', mulaiIstirahat: this.sakit.mulai, lamaHari: surat.sakit.hari, catatan: this.sakit.catatan || null };
    } else {
      if (!this.sehat.keperluan.trim()) return this.galat.set('Isi keperluan surat keterangan sehat.');
      surat.sehat = { ...this.sehat };
      body = { jenis: 'SEHAT', keperluan: this.sehat.keperluan, hasil: this.sehat.hasil, catatan: this.sehat.catatan || null, lamaHari: 0 };
    }
    this.galat.set('');
    try {
      await this.klinik.ubahKunjungan(k.id, { ...this.isian(), resume: this.resumeTerisi(), surat });
      await this.api.post('/surat-keterangan', { kunjunganId: k.id, diagnosis: this.labelDiagnosis() || null, ...body });
      this.muatSuratKeterangan();
      this.klinik.beriTahu(`Surat ${jenis} diajukan ke pendaftaran. Pasien mengambil di pendaftaran.`);
    } catch (e) {
      this.galat.set(e instanceof ApiError ? e.message : 'Surat gagal diajukan.');
    }
  }

  /** Simpan isian surat ke detail kunjungan, lalu buka halaman cetaknya (di tab yang sama). */
  protected async cetakSurat(jenis: JenisSurat) {
    const k = this.k();
    const surat: SuratDokter = { ...(k.surat ?? {}) };
    if (jenis === 'sakit') {
      if (!this.sakit.mulai || !(Number(this.sakit.hari) >= 1)) return this.galat.set('Isi tanggal mulai dan lama istirahat (hari).');
      surat.sakit = { ...this.sakit, hari: Math.floor(Number(this.sakit.hari)) };
    } else if (jenis === 'sehat') {
      if (!this.sehat.keperluan.trim()) return this.galat.set('Isi keperluan surat keterangan sehat.');
      surat.sehat = { ...this.sehat };
    } else {
      if (!this.rujukan.tujuan.trim() || !this.rujukan.alasan.trim()) return this.galat.set('Isi rumah sakit tujuan dan alasan rujukan.');
      if (!this.diagnosis()) return this.galat.set('Pilih diagnosis utama dulu, karena dicantumkan di surat rujukan.');
      surat.rujukan = { ...this.rujukan };
    }
    this.galat.set('');
    try {
      await this.klinik.ubahKunjungan(k.id, { ...this.isian(), resume: this.resumeTerisi(), surat });
      this.router.navigate(['/staff/cetak/surat', k.id, jenis]);
    } catch (e) {
      this.galat.set(e instanceof ApiError ? e.message : 'Surat gagal disimpan.');
    }
  }

  /** Pasien poli perlu dirawat: buat admisi rawat inap, lalu kunjungan poli diteruskan ke kasir seperti biasa. */
  protected async rawatInap() {
    if (!this.wajibDiagnosis()) return;
    if (!this.kamarId) return this.galat.set('Pilih kamar rawat inap.');
    const k = this.k();
    if (!confirm(`Rawat inapkan ${k.nama} di ${this.kamar().find((x) => x.id === this.kamarId)?.nama}?`)) return;
    this.proses.set(true);
    try {
      await this.api.post('/rawat-inap', {
        pasienId: k.pasienId, kamarId: this.kamarId, dokterId: k.dokterId, asalMasuk: 'Poli',
        // Multi-penjamin: penjamin rawat inap dipilih di sini (default penjamin poli), terpisah dari tagihan poli.
        penjamin: this.penjaminRi?.kategori ?? k.penjamin, penjaminPasienId: this.penjaminRi?.id ?? null,
        diagnosisMasuk: labelIcd(this.diagnosis()), kunjunganId: k.id,
      });
      await this.klinik.pindahStatus(k.id, 'BILLING', { ...this.isian(), resume: this.resumeTerisi() },
        `${k.nama} masuk rawat inap. Kunjungan poli diteruskan ke kasir.`);
    } catch (e) {
      this.galat.set(e instanceof ApiError ? e.message : 'Admisi rawat inap gagal.');
    } finally {
      this.proses.set(false);
    }
  }
}

@Component({
  selector: 'app-pemeriksaan',
  imports: [PageHeader, DaftarPasien, Kosong, FormPeriksa],
  template: `
    <app-page-header judul="Pemeriksaan" sub="Isi SOAP, diagnosis, tindakan, resep, order penunjang, dan surat." />
    <div class="grid grid-cols-1 lg:grid-cols-[300px_minmax(0,1fr)] gap-4 items-start">
      <app-daftar-pasien judul="Antrean dokter" [daftar]="daftar()" [pilihId]="terpilih()[0]?.id" (pilih)="pilih.set($event)" kosong="Pasien muncul setelah triage selesai." />
      <section class="bg-base-100 border border-base-300 rounded-box p-5">
        @for (k of terpilih(); track k.id) { <app-form-periksa [k]="k" /> } @empty { <app-kosong judul="Tidak ada pasien untuk diperiksa" /> }
      </section>
    </div>
  `,
})
export class Pemeriksaan {
  private readonly klinik = inject(Klinik);
  protected readonly pilih = signal<number | null>(null);
  protected readonly daftar = computed(() => this.klinik.kunjungan().filter((k) => k.status === 'IN_CONSULTATION'));
  protected readonly terpilih = computed(() => {
    const k = this.daftar().find((x) => x.id === this.pilih()) ?? this.daftar()[0];
    return k ? [k] : [];
  });
}
