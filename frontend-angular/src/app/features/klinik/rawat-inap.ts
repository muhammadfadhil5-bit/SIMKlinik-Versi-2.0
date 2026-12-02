import { Component, DestroyRef, computed, effect, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { LucideAngularModule, Plus, Search } from 'lucide-angular';
import { Api, ApiError } from '../../core/api';
import { Auth } from '../../core/auth';
import { Klinik } from '../../core/klinik';
import { CARA_PULANG, Kamar, METODE_BAYAR, PENJAMIN_LAYANAN, RawatInap, STATUS_INAP, jamTanggal } from '../../core/layanan';
import { Pasien, punyaAlergi } from '../../core/model';
import { ICD10 } from '../../data/klinik-data';
import { FormInformedConsent, RiwayatBerobat } from '../../shared/rekam-medis';
import { ResepLayananPasien } from '../../shared/resep-layanan';
import { TindakanLayanan } from '../../shared/tindakan-layanan';
import { TagihanLayanan } from '../../shared/tagihan-layanan';
import { LabLayananPasien } from '../../shared/lab-layanan';
import { PilihPenjamin, PilihanPenjamin, labelPenjamin } from '../../shared/pilih-penjamin';
import { HasilSplitBayar, SplitBayar } from '../../shared/split-bayar';
import { RincianTagihan } from '../../shared/tagihan-layanan';
import { Kosong, PageHeader } from '../../shared/ui';

type Tampilan = 'pasien' | 'kamar' | 'admisi';

// Rawat inap (versi dasar): admisi ke kamar & bed → CPPT / visite → pindah kamar → pulang → pelunasan di kasir.
@Component({
  selector: 'app-rawat-inap',
  imports: [FormsModule, LucideAngularModule, PageHeader, Kosong, RiwayatBerobat, FormInformedConsent, ResepLayananPasien, TindakanLayanan, TagihanLayanan, LabLayananPasien, PilihPenjamin, SplitBayar],
  template: `
    <app-page-header judul="Rawat Inap" sub="Kamar dan bed, catatan perkembangan pasien (CPPT), visite dokter, pulang, dan pelunasan.">
      <div class="flex gap-2">
        <div role="tablist" class="tabs tabs-box tabs-sm">
          <button role="tab" class="tab" [class.tab-active]="tampilan() === 'pasien'" (click)="tampilan.set('pasien')">Pasien</button>
          <button role="tab" class="tab" [class.tab-active]="tampilan() === 'kamar'" (click)="tampilan.set('kamar')">Kamar</button>
        </div>
        @if (punya('Pendaftaran') || punya('Perawat') || punya('Dokter')) {
          <button type="button" class="btn btn-primary btn-sm" (click)="bukaAdmisi()"><lucide-icon [img]="ikon.Plus" class="size-4" /> Admisi</button>
        }
      </div>
    </app-page-header>

    @switch (tampilan()) {
      @case ('kamar') {
        <div class="grid gap-3 sm:grid-cols-2 lg:grid-cols-3">
          @for (k of kamar(); track k.id) {
            <section class="bg-base-100 border border-base-300 rounded-box p-4">
              <p class="font-extrabold">{{ k.nama }}</p>
              <p class="text-xs text-base-content/70">{{ k.kode }} · {{ k.kelas }} · {{ rupiah(k.tarifPerHari) }}/hari (tarif pusat)</p>
              <div class="flex flex-wrap gap-1.5 mt-3">
                @for (b of bed(k); track b) {
                  <span class="badge" [class]="k.bedTerisi.includes(b) ? 'badge-error' : 'badge-success badge-soft'">Bed {{ b }}{{ k.bedTerisi.includes(b) ? ' · terisi' : '' }}</span>
                }
              </div>
            </section>
          } @empty { <app-kosong judul="Belum ada kamar" sub="Kamar rawat inap hanya ada di Klinik Utama." /> }
        </div>
      }
      @case ('admisi') {
        <section class="bg-base-100 border border-base-300 rounded-box p-5 max-w-3xl">
          <h2 class="font-extrabold mb-3">Admisi rawat inap</h2>
          <label class="input w-full"><lucide-icon [img]="ikon.Search" class="size-4 opacity-60" />
            <input type="search" placeholder="Cari pasien: nama, NIK, nomor RM" [ngModel]="cari()" (ngModelChange)="cari.set($event)" /></label>
          <ul class="mt-2 space-y-1 max-h-44 overflow-y-auto">
            @for (p of hasilCari(); track p.id) {
              <li><button type="button" class="w-full text-left rounded border p-2 text-sm cursor-pointer" (click)="pasien.set(p)"
                [class]="pasien()?.id === p.id ? 'border-primary bg-primary/10' : 'border-base-300 hover:bg-base-200'"><b>{{ p.nama }}</b> · {{ p.rm }}</button></li>
            }
          </ul>
          @if (!punya('Pendaftaran')) { <p class="text-xs text-base-content/60 mt-1">Pencarian pasien hanya untuk petugas pendaftaran. Pasien dari IGD masuk otomatis lewat disposisi IGD.</p> }
          <form class="grid sm:grid-cols-2 gap-3 mt-4" (ngSubmit)="admisi()" novalidate>
            <label class="block"><span class="block text-sm font-semibold mb-1.5">Kamar</span>
              <select class="select w-full" name="kamar" [(ngModel)]="adm.kamarId">
                <option [ngValue]="null">Pilih kamar</option>
                @for (k of kamar(); track k.id) { <option [ngValue]="k.id" [disabled]="k.terisi >= k.jumlahBed">{{ k.nama }} · {{ k.jumlahBed - k.terisi }} bed kosong</option> }
              </select></label>
            <label class="block"><span class="block text-sm font-semibold mb-1.5">Dokter penanggung jawab (DPJP)</span>
              <select class="select w-full" name="dpjp" [(ngModel)]="adm.dokterId">
                <option [ngValue]="null">-</option>
                @for (d of klinik.dokterUnik(); track d.id) { <option [ngValue]="d.id">{{ d.nama }}</option> }
              </select></label>
            <div class="block"><span class="block text-sm font-semibold mb-1.5">Penjamin rawat inap</span>
              @if (pasien(); as ps) { <app-pilih-penjamin [pasienId]="ps.id" bawaan="Umum" (pilihan)="adm.penjaminPasienId = $event.id; adm.penjamin = $event.kategori" /> }
              @else { <p class="text-xs text-base-content/60">Pilih pasien dulu.</p> }</div>
            <label class="block"><span class="block text-sm font-semibold mb-1.5">Asal masuk</span>
              <select class="select w-full" name="asal" [(ngModel)]="adm.asalMasuk"><option value="Poli">Poli</option><option value="Rujukan">Rujukan</option></select></label>
            <label class="block sm:col-span-2"><span class="block text-sm font-semibold mb-1.5">Diagnosis masuk<span class="text-error"> *</span></span>
              <input class="input w-full" name="dxMasuk" list="icd-ri" maxlength="200" [(ngModel)]="adm.diagnosisMasuk" />
              <datalist id="icd-ri">@for (d of icd10; track d.kode) { <option [value]="d.kode + ' · ' + d.nama"></option> }</datalist></label>
            @if (galat()) { <p class="text-error text-sm sm:col-span-2">{{ galat() }}</p> }
            <div class="sm:col-span-2 flex gap-2">
              <button class="btn btn-primary flex-1" [disabled]="!pasien() || proses()">Rawat inapkan{{ pasien() ? ' · ' + pasien()!.nama : '' }}</button>
              <button type="button" class="btn btn-ghost" (click)="tampilan.set('pasien')">Batal</button>
            </div>
          </form>
        </section>
      }
      @default {
        <div class="grid grid-cols-1 lg:grid-cols-[320px_minmax(0,1fr)] gap-4 items-start">
          <section class="bg-base-100 border border-base-300 rounded-box overflow-hidden">
            <h2 class="font-bold px-4 py-3 border-b border-base-300 flex justify-between">Pasien <span class="badge badge-sm badge-neutral">{{ dirawat() }} dirawat</span></h2>
            <ul class="divide-y divide-base-300">
              @for (r of daftar(); track r.id) {
                <li><button type="button" class="w-full text-left px-4 py-3 cursor-pointer" (click)="pilih.set(r.id)"
                  [class]="pilih() === r.id ? 'bg-primary/10' : 'hover:bg-base-200'" [class.opacity-60]="r.status === 'PULANG'">
                  <span class="block font-semibold truncate">{{ r.nama }}</span>
                  <span class="block text-xs text-base-content/70 truncate">{{ r.kamar }} bed {{ r.nomorBed }} · hari ke-{{ r.hariRawat }} · {{ statusInap[r.status] }}</span>
                </button></li>
              } @empty { <app-kosong judul="Belum ada pasien rawat inap" /> }
            </ul>
          </section>

          <section class="bg-base-100 border border-base-300 rounded-box p-5">
            @if (detail(); as r) {
              <div class="flex flex-wrap justify-between gap-3 pb-3 mb-4 border-b border-base-300">
                <div>
                  <p class="text-xl font-extrabold">{{ r.nama }}</p>
                  <p class="text-sm text-base-content/70">{{ r.rm }} · {{ r.penjamin }} · masuk {{ jam(r.masuk) }} dari {{ r.asalMasuk }}</p>
                  @if (punyaAlergi(r.alergi)) { <p class="text-sm text-error font-semibold">⚠ Alergi: {{ r.alergi }}</p> }
                  <p class="text-sm">DPJP: {{ r.dokter ?? '-' }} · Diagnosis masuk: {{ r.diagnosisMasuk }}</p>
                </div>
                <div class="text-right">
                  <p class="font-extrabold">{{ r.nomor }}</p>
                  <p class="text-sm">{{ r.kamar }} · bed {{ r.nomorBed }}</p>
                  <span class="badge badge-sm">{{ statusInap[r.status] }}</span>
                </div>
              </div>

              @if (medis()) {
                <div class="grid sm:grid-cols-2 gap-2 mb-4">
                  <app-riwayat-berobat [pasienId]="r.pasienId" />
                  <app-informed-consent konteks="RI" [refId]="r.id" [bolehTambah]="r.status === 'DIRAWAT'" />
                </div>
              }

              <!-- Tagihan berjalan: kamar per segmen (sensus tengah malam), visite, obat & racikan, BHP, tindakan, lab (dihitung server). -->
              <!-- Penjamin rawat inap per rentang waktu (multi-penjamin); bisa diganti di tengah perawatan dengan alasan -->
              <div class="rounded-box border border-base-300 p-3 text-sm mb-2">
                <p class="font-bold">Penjamin: {{ r.namaPenjamin ?? r.penjamin }}</p>
                @if ((r.periodePenjamin ?? []).length > 1) {
                  <ul class="text-xs text-base-content/70 mt-1">
                    @for (p of r.periodePenjamin ?? []; track p.id) { <li>{{ jam(p.mulai) }} – {{ p.selesai ? jam(p.selesai) : 'sekarang' }} · <b>{{ p.nama }}</b>@if (p.nomorKartu) { ({{ p.nomorKartu }}) }@if (p.alasan) { · {{ p.alasan }} ({{ p.olehNama }}) }</li> }
                  </ul>
                }
                @if (r.status !== 'PULANG' && (punya('Pendaftaran') || punya('Kasir'))) {
                  @if (!gantiPj()) { <button type="button" class="btn btn-xs btn-ghost mt-1" (click)="gantiPj.set(true)">Ganti penjamin</button> }
                  @else {
                    <div class="grid gap-2 mt-2">
                      <app-pilih-penjamin [pasienId]="r.pasienId" [bawaan]="r.penjamin" (pilihan)="pjBaru = $event" />
                      <input class="input input-sm" name="alasanPj" maxlength="300" placeholder="Alasan ganti penjamin (wajib), mis. hari ke-3 beralih ke BPJS" [(ngModel)]="alasanPj" />
                      <p class="text-xs text-base-content/60">Item sebelum sekarang tetap di penjamin lama; sesudahnya masuk penjamin baru (kamar dihitung per malam).</p>
                      <div class="flex gap-2"><button type="button" class="btn btn-sm btn-primary" [disabled]="proses()" (click)="gantiPenjamin(r)">Simpan</button>
                        <button type="button" class="btn btn-sm btn-ghost" (click)="gantiPj.set(false)">Batal</button></div>
                    </div>
                  }
                }
              </div>
              <app-tagihan-layanan konteks="RI" [refId]="r.id" [versi]="versiTagihan()" [bolehPindah]="punya('Kasir') && r.status !== 'PULANG'" (berubah)="tagihanRi.set($event)"
                [judul]="r.status === 'DIRAWAT' ? 'Tagihan berjalan sampai saat ini' : 'Rincian tagihan akhir'" />
              <div class="rounded-box bg-base-200 p-3 text-sm mb-4 mt-1">
                <p class="font-bold">Total: {{ rupiah(r.total) }} · dibayar pasien sendiri {{ rupiah(tagihanRi()?.totalPasien ?? 0) }}</p>
                @if (r.status === 'PULANG') { <p class="text-success font-semibold">Lunas · {{ r.metodeBayar }} · dibayar pasien {{ rupiah(r.dibayarPasien) }}</p>
                  @if (punya('Kasir')) { <button type="button" class="btn btn-xs btn-outline mt-1" (click)="router.navigate(['/staff/cetak/struk-klinik', 'RI', r.id])">Struk</button> } }
                @if (r.status === 'MENUNGGU_BAYAR') {
                  @if (punya('Kasir')) {
                    @if ((tagihanRi()?.totalPasien ?? 0) > 0) { <div class="mt-2"><app-split-bayar [total]="tagihanRi()!.totalPasien" (berubah)="splitRi.set($event)" /></div> }
                    <div class="flex gap-2 mt-2">
                      <button type="button" class="btn btn-sm btn-primary" [disabled]="proses() || ((tagihanRi()?.totalPasien ?? 0) > 0 && !splitRi()?.valid)" (click)="bayar(r)">Catat pelunasan</button>
                    </div>
                  } @else { <p class="text-base-content/70">Menunggu pelunasan di kasir.</p> }
                }
              </div>

              <!-- Resep obat selama dirawat: dokter meminta, farmasi menyerahkan, masuk tagihan saat pulang -->
              @if (medis() || punya('Kasir')) {
                <div class="mb-4">
                  <app-resep-layanan konteks="RI" [refId]="r.id" [alergi]="r.alergi" [aktif]="r.status === 'DIRAWAT'" [tampilHarga]="punya('Kasir')"
                    (berubah)="obatRi.set($event); versiTagihan.set(versiTagihan() + 1)" />
                </div>
                <div class="mb-4">
                  <app-tindakan-layanan konteks="RI" [refId]="r.id" [aktif]="r.status === 'DIRAWAT'" [tampilHarga]="punya('Kasir')"
                    (berubah)="versiTagihan.set(versiTagihan() + 1)" />
                </div>
                <div class="mb-4">
                  <app-lab-layanan konteks="RI" [refId]="r.id" [aktif]="r.status === 'DIRAWAT'" [tampilHarga]="punya('Kasir')" (berubah)="versiTagihan.set(versiTagihan() + 1)" />
                </div>
              }

              @if (r.status === 'DIRAWAT') {
                @if (tenagaKesehatan()) {
                  <h3 class="font-extrabold">Tambah catatan</h3>
                  <div class="grid sm:grid-cols-2 gap-2 mt-2">
                    @if (punya('Dokter')) {
                      <select class="select select-sm sm:col-span-2" name="jenisCatatan" [(ngModel)]="cat.jenis">
                        <option value="VISITE">Visite dokter (masuk tagihan)</option><option value="CPPT">CPPT</option>
                      </select>
                    }
                    <textarea class="textarea textarea-sm" rows="2" name="s" placeholder="S - subjektif" [(ngModel)]="cat.subjektif"></textarea>
                    <textarea class="textarea textarea-sm" rows="2" name="o" placeholder="O - objektif / tanda vital" [(ngModel)]="cat.objektif"></textarea>
                    <textarea class="textarea textarea-sm" rows="2" name="a" placeholder="A - asesmen" [(ngModel)]="cat.asesmen"></textarea>
                    <textarea class="textarea textarea-sm" rows="2" name="p" placeholder="P - rencana" [(ngModel)]="cat.rencana"></textarea>
                    <textarea class="textarea textarea-sm sm:col-span-2" rows="1" name="instruksi" placeholder="Instruksi (untuk perawat / farmasi)" [(ngModel)]="cat.instruksi"></textarea>
                  </div>
                  <button type="button" class="btn btn-sm btn-primary mt-2" [disabled]="proses()" (click)="simpanCatatan(r)">Simpan catatan</button>
                }

                <div class="grid sm:grid-cols-2 gap-4 mt-5">
                  @if (punya('Perawat') || punya('Pendaftaran') || punya('Dokter')) {
                    <div>
                      <h3 class="font-extrabold">Pindah kamar</h3>
                      <div class="flex gap-2 mt-2">
                        <select class="select select-sm flex-1" name="kamarBaru" [(ngModel)]="pindah.kamarId">
                          <option [ngValue]="null">Pilih kamar</option>
                          @for (k of kamar(); track k.id) { <option [ngValue]="k.id" [disabled]="k.id === r.kamarId || k.terisi >= k.jumlahBed">{{ k.nama }} ({{ k.jumlahBed - k.terisi }})</option> }
                        </select>
                        <button type="button" class="btn btn-sm" [disabled]="!pindah.kamarId || proses()" (click)="pindahKamar(r)">Pindah</button>
                      </div>
                      <input class="input input-sm w-full mt-2" name="alasanPindah" maxlength="200" placeholder="Alasan (opsional)" [(ngModel)]="pindah.alasan" />
                    </div>
                  }
                  @if (punya('Dokter')) {
                    <div>
                      <h3 class="font-extrabold">Pulangkan pasien</h3>
                      <select class="select select-sm w-full mt-2" name="caraPulang" [(ngModel)]="plg.caraPulang">@for (c of caraPulang; track c) { <option [value]="c">{{ c }}</option> }</select>
                      <input class="input input-sm w-full mt-2" name="dxAkhir" list="icd-ri2" maxlength="200" placeholder="Diagnosis akhir" [(ngModel)]="plg.diagnosisAkhir" />
                      <datalist id="icd-ri2">@for (d of icd10; track d.kode) { <option [value]="d.kode + ' · ' + d.nama"></option> }</datalist>
                      <textarea class="textarea textarea-sm w-full mt-2" rows="2" name="ringkasan" maxlength="2000" placeholder="Ringkasan perawatan (resume pulang)" [(ngModel)]="plg.ringkasanPulang"></textarea>
                      <textarea class="textarea textarea-sm w-full mt-2" rows="1" name="instruksiPulang" maxlength="1000" placeholder="Instruksi pulang / kontrol" [(ngModel)]="plg.instruksiPulang"></textarea>
                      <button type="button" class="btn btn-sm btn-error mt-2" [disabled]="proses()" (click)="pulangkan(r)">Pulangkan & hitung tagihan</button>
                    </div>
                  }
                </div>
              } @else if (r.ringkasanPulang) {
                <div class="text-sm">
                  <h3 class="font-extrabold">Resume pulang</h3>
                  <p>Pulang {{ jam(r.keluar) }} · {{ r.caraPulang }} · Diagnosis akhir: {{ r.diagnosisAkhir }}</p>
                  <p class="mt-1">{{ r.ringkasanPulang }}</p>
                  @if (r.instruksiPulang) { <p class="mt-1"><b>Instruksi:</b> {{ r.instruksiPulang }}</p> }
                </div>
              }
              @if (galat()) { <p role="alert" class="text-error text-sm font-semibold mt-3">{{ galat() }}</p> }

              <h3 class="font-extrabold mt-6">Catatan perkembangan (CPPT) @if (auth.lihatKlinis()) { <span class="badge badge-xs badge-info badge-soft align-middle ml-1">Mode lihat saja</span> }</h3>
              <ol class="mt-2 space-y-2">
                @for (c of r.catatan ?? []; track c.id) {
                  <li class="border-l-4 pl-3 text-sm" [class]="c.jenis === 'VISITE' ? 'border-primary' : c.profesi === 'Perawat' ? 'border-info' : 'border-base-300'">
                    <p class="font-semibold">{{ jam(c.waktu) }} · {{ c.jenis === 'VISITE' ? 'Visite' : c.profesi }} · {{ c.olehNama }}</p>
                    @if (c.keterangan) { <p class="text-base-content/70">{{ c.keterangan }}</p> }
                    @if (c.subjektif) { <p><b>S</b> {{ c.subjektif }}</p> }
                    @if (c.objektif) { <p><b>O</b> {{ c.objektif }}</p> }
                    @if (c.asesmen) { <p><b>A</b> {{ c.asesmen }}</p> }
                    @if (c.rencana) { <p><b>P</b> {{ c.rencana }}</p> }
                    @if (c.instruksi) { <p><b>Instruksi</b> {{ c.instruksi }}</p> }
                  </li>
                }
              </ol>
            } @else {
              <app-kosong judul="Pilih pasien rawat inap" />
            }
          </section>
        </div>
      }
    }
  `,
})
export class RawatInapPage {
  protected readonly punyaAlergi = punyaAlergi;
  protected readonly klinik = inject(Klinik);
  private readonly api = inject(Api);
  protected readonly auth = inject(Auth);
  protected readonly ikon = { Plus, Search };
  protected readonly statusInap = STATUS_INAP;
  protected readonly penjamin = PENJAMIN_LAYANAN;
  protected readonly metodeBayar = METODE_BAYAR;
  protected readonly caraPulang = CARA_PULANG;
  protected readonly icd10 = ICD10;
  protected readonly jam = jamTanggal;

  protected readonly tampilan = signal<Tampilan>('pasien');
  protected readonly daftar = signal<RawatInap[]>([]);
  protected readonly kamar = signal<Kamar[]>([]);
  protected readonly pilih = signal<number | null>(null);
  protected readonly detail = signal<RawatInap | null>(null);
  protected readonly proses = signal(false);
  protected readonly galat = signal('');
  protected readonly dirawat = computed(() => this.daftar().filter((r) => r.status === 'DIRAWAT').length);
  /** Ringkasan resep rawat inap pasien terpilih: total obat diserahkan dan yang masih menunggu farmasi. */
  protected readonly obatRi = signal({ total: 0, menunggu: 0 });
  /** Dinaikkan setiap layanan berubah supaya rincian tagihan berjalan dimuat ulang. */
  protected readonly versiTagihan = signal(0);
  protected readonly medis = computed(() => this.punya('Dokter') || this.punya('Perawat') || this.punya('KepalaKlinik'));

  protected readonly cari = signal('');
  protected readonly hasilCari = signal<Pasien[]>([]);
  protected readonly pasien = signal<Pasien | null>(null);
  protected adm = { kamarId: null as number | null, dokterId: null as number | null, penjamin: 'Umum', penjaminPasienId: null as number | null, asalMasuk: 'Poli', diagnosisMasuk: '' };
  protected readonly tagihanRi = signal<RincianTagihan | null>(null);
  protected readonly splitRi = signal<HasilSplitBayar | null>(null);
  protected readonly router = inject(Router);
  protected readonly gantiPj = signal(false);
  protected pjBaru: PilihanPenjamin | null = null;
  protected alasanPj = '';
  protected readonly labelPj = labelPenjamin;
  protected cat = this.catKosong();
  protected pindah = { kamarId: null as number | null, alasan: '' };
  protected plg = { caraPulang: CARA_PULANG[0], diagnosisAkhir: '', ringkasanPulang: '', instruksiPulang: '' };
  protected metode = METODE_BAYAR[0];

  constructor() {
    this.muat();
    const t = setInterval(() => this.muat(), 6000);
    inject(DestroyRef).onDestroy(() => clearInterval(t));
    // Pasien terpilih berganti: muat detail (CPPT) dan kosongkan form.
    effect(() => {
      const id = this.pilih() ?? this.daftar()[0]?.id ?? null;
      if (id === null) { this.detail.set(null); return; }
      if (this.detail()?.id !== id) { this.resetForm(); this.muatDetail(id); }
    });
    effect((onCleanup) => {
      const kata = this.cari().trim();
      if (this.tampilan() !== 'admisi' || !this.punya('Pendaftaran')) return;
      const t2 = setTimeout(() => this.api.get<Pasien[]>(`/pasien?cari=${encodeURIComponent(kata)}`).then((d) => this.hasilCari.set(d)).catch(() => {}), 250);
      onCleanup(() => clearTimeout(t2));
    });
  }

  /** Boleh mengerjakan tugas peran ini (kepala klinik boleh semua kecuali tugas dokter). */
  protected punya(peran: string) { return this.auth.bisa(peran); }
  /** CPPT (format SOAP) hanya diisi perawat dan dokter yang merawat, bukan kepala klinik. */
  protected tenagaKesehatan() { return (this.auth.user()?.roles ?? []).some((r) => r === 'Perawat' || r === 'Dokter'); }
  protected rupiah(n: number) { return 'Rp' + n.toLocaleString('id-ID'); }
  protected bed(k: Kamar) { return Array.from({ length: k.jumlahBed }, (_, i) => i + 1); }
  private catKosong() { return { jenis: this.punya('Dokter') ? 'VISITE' : 'CPPT', subjektif: '', objektif: '', asesmen: '', rencana: '', instruksi: '' }; }
  private resetForm() {
    this.cat = this.catKosong();
    this.pindah = { kamarId: null, alasan: '' };
    this.plg = { caraPulang: CARA_PULANG[0], diagnosisAkhir: '', ringkasanPulang: '', instruksiPulang: '' };
    this.galat.set('');
  }

  private async muat() {
    try {
      const [d, k] = await Promise.all([this.api.get<RawatInap[]>('/rawat-inap'), this.api.get<Kamar[]>('/rawat-inap/kamar')]);
      this.daftar.set(d);
      this.kamar.set(k);
      const id = this.detail()?.id;
      if (id) { this.muatDetail(id); this.versiTagihan.update((v) => v + 1); }
    } catch { /* dicoba lagi */ }
  }

  private async muatDetail(id: number) {
    try { this.detail.set(await this.api.get<RawatInap>(`/rawat-inap/${id}`)); } catch { /* biarkan */ }
  }

  protected bukaAdmisi() {
    this.tampilan.set('admisi');
    this.pasien.set(null);
    this.adm = { kamarId: null, dokterId: null, penjamin: 'Umum', penjaminPasienId: null, asalMasuk: 'Poli', diagnosisMasuk: '' };
    this.galat.set('');
  }

  private async jalankan(aksi: () => Promise<RawatInap>, pesan: string) {
    this.proses.set(true);
    this.galat.set('');
    try {
      const r = await aksi();
      this.detail.set(r);
      this.pilih.set(r.id);
      await this.muat();
      this.klinik.beriTahu(pesan);
      return true;
    } catch (e) { this.galat.set(e instanceof ApiError ? e.message : 'Perintah gagal.'); return false; }
    finally { this.proses.set(false); }
  }

  protected async admisi() {
    if (!this.adm.kamarId) return this.galat.set('Pilih kamar.');
    if (!this.adm.diagnosisMasuk.trim()) return this.galat.set('Isi diagnosis masuk.');
    const p = this.pasien()!;
    const ok = await this.jalankan(() => this.api.post<RawatInap>('/rawat-inap', { pasienId: p.id, ...this.adm }), `${p.nama} masuk rawat inap.`);
    if (ok) this.tampilan.set('pasien');
  }

  protected async simpanCatatan(r: RawatInap) {
    if (await this.jalankan(() => this.api.post<RawatInap>(`/rawat-inap/${r.id}/catatan`, this.cat), 'Catatan tersimpan.')) this.cat = this.catKosong();
  }

  protected async pindahKamar(r: RawatInap) {
    if (await this.jalankan(() => this.api.post<RawatInap>(`/rawat-inap/${r.id}/pindah-kamar`, this.pindah), `${r.nama} pindah kamar.`))
      this.pindah = { kamarId: null, alasan: '' };
  }

  protected pulangkan(r: RawatInap) {
    if (!this.plg.diagnosisAkhir.trim() || !this.plg.ringkasanPulang.trim()) return this.galat.set('Isi diagnosis akhir dan ringkasan perawatan.');
    return this.jalankan(() => this.api.post<RawatInap>(`/rawat-inap/${r.id}/pulang`, this.plg), `${r.nama} dipulangkan, tagihan diteruskan ke kasir.`);
  }

  protected async gantiPenjamin(r: RawatInap) {
    if (!this.pjBaru) return this.galat.set('Pilih penjamin baru.');
    if (this.alasanPj.trim().length < 3) return this.galat.set('Tulis alasan ganti penjamin.');
    const ok = await this.jalankan(() => this.api.post<RawatInap>(`/rawat-inap/${r.id}/penjamin`,
      { penjaminPasienId: this.pjBaru!.id, kategori: this.pjBaru!.kategori, alasan: this.alasanPj }), `Penjamin ${r.nomor} diganti ke ${this.pjBaru.nama}.`);
    if (ok) { this.gantiPj.set(false); this.alasanPj = ''; this.versiTagihan.update((v) => v + 1); }
  }

  protected async bayar(r: RawatInap) {
    const pembayaran = (this.tagihanRi()?.totalPasien ?? 0) > 0 ? this.splitRi()?.baris ?? null : null;
    // Lunas → struk langsung tampil (cetak otomatis sesuai pengaturan printer; QR penilaian di bawah struk).
    if (await this.jalankan(() => this.api.post<RawatInap>(`/rawat-inap/${r.id}/bayar`, { metode: 'Tunai', pembayaran }), `Pelunasan ${r.nomor} tercatat.`))
      this.router.navigate(['/staff/cetak/struk-klinik', 'RI', r.id]);
  }
}
