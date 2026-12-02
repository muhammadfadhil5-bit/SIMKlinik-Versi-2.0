import { Component, DestroyRef, computed, effect, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { LucideAngularModule, Plus, Search } from 'lucide-angular';
import { Api, ApiError } from '../../core/api';
import { Auth } from '../../core/auth';
import { Klinik } from '../../core/klinik';
import { CatatanIgd, DISPOSISI, Igd, Kamar, METODE_BAYAR, PENJAMIN_LAYANAN, STATUS_IGD, TRIASE, Triase, jamTanggal } from '../../core/layanan';
import { Pasien, punyaAlergi } from '../../core/model';
import { ICD10 } from '../../data/klinik-data';
import { FormInformedConsent, RiwayatBerobat } from '../../shared/rekam-medis';
import { ResepLayananPasien } from '../../shared/resep-layanan';
import { PilihPenjamin } from '../../shared/pilih-penjamin';
import { HasilSplitBayar, SplitBayar } from '../../shared/split-bayar';
import { RincianTagihan } from '../../shared/tagihan-layanan';
import { TindakanLayanan } from '../../shared/tindakan-layanan';
import { TagihanLayanan } from '../../shared/tagihan-layanan';
import { LabLayananPasien } from '../../shared/lab-layanan';
import { Kosong, PageHeader } from '../../shared/ui';

const CARA_DATANG = ['Datang sendiri', 'Diantar keluarga', 'Ambulans', 'Rujukan', 'Polisi / lainnya'];

// Instalasi Gawat Darurat (versi dasar):
// pendaftaran cepat → triase warna + tanda vital (perawat/dokter) → penanganan (dokter) → disposisi → bayar di kasir.
@Component({
  selector: 'app-igd',
  imports: [FormsModule, LucideAngularModule, PageHeader, Kosong, RiwayatBerobat, FormInformedConsent, ResepLayananPasien, TindakanLayanan, TagihanLayanan, LabLayananPasien, PilihPenjamin, SplitBayar],
  template: `
    <app-page-header judul="IGD" sub="Instalasi Gawat Darurat 24 jam: triase, penanganan, dan disposisi.">
      @if (punya('Pendaftaran') || punya('Perawat')) {
        <button type="button" class="btn btn-error btn-sm" (click)="bukaDaftar()"><lucide-icon [img]="ikon.Plus" class="size-4" /> Pasien IGD</button>
      }
    </app-page-header>

    <div class="grid grid-cols-1 lg:grid-cols-[320px_minmax(0,1fr)] gap-4 items-start">
      <section class="bg-base-100 border border-base-300 rounded-box overflow-hidden">
        <h2 class="font-bold px-4 py-3 border-b border-base-300 flex justify-between">Pasien IGD <span class="badge badge-sm badge-neutral">{{ aktif().length }} aktif</span></h2>
        <ul class="divide-y divide-base-300">
          @for (g of daftar(); track g.id) {
            <li>
              <button type="button" class="w-full text-left px-4 py-3 flex gap-3 items-center cursor-pointer" (click)="pilih.set(g.id); modeDaftar.set(false)"
                [class]="terpilih()?.id === g.id && !modeDaftar() ? 'bg-primary/10' : 'hover:bg-base-200'" [class.opacity-60]="g.status === 'SELESAI'">
                <span class="w-2.5 self-stretch rounded" [class]="kelasTriase(g.triase)"></span>
                <span class="min-w-0 flex-1">
                  <span class="block font-semibold truncate">{{ g.nomor }} · {{ g.nama }}@if (g.pasienBelumLengkap) { <span class="text-warning" title="Data pasien belum lengkap"> •</span> }</span>
                  <span class="block text-xs text-base-content/70 truncate">{{ statusIgd[g.status] }} · {{ g.keluhanUtama }}</span>
                </span>
              </button>
            </li>
          } @empty { <app-kosong judul="Belum ada pasien IGD" /> }
        </ul>
      </section>

      <section class="bg-base-100 border border-base-300 rounded-box p-5">
        @if (modeDaftar()) {
          <h2 class="font-extrabold mb-3">Pendaftaran cepat IGD</h2>
          <div role="tablist" class="tabs tabs-box tabs-sm mb-3 w-fit">
            <button type="button" role="tab" class="tab" [class.tab-active]="!darurat()" [attr.aria-selected]="!darurat()" (click)="darurat.set(false)">Pasien lama</button>
            <button type="button" role="tab" class="tab" [class.tab-active]="darurat()" [attr.aria-selected]="darurat()" (click)="darurat.set(true)">Pasien baru (darurat)</button>
          </div>
          @if (!darurat()) {
            <label class="input w-full"><lucide-icon [img]="ikon.Search" class="size-4 opacity-60" />
              <input type="search" placeholder="Cari pasien: nama, NIK, nomor RM" [ngModel]="cari()" (ngModelChange)="cari.set($event)" /></label>
            <ul class="mt-2 space-y-1 max-h-48 overflow-y-auto">
              @for (p of hasilCari(); track p.id) {
                <li><button type="button" class="w-full text-left rounded border p-2 text-sm cursor-pointer" (click)="pasien.set(p)"
                  [class]="pasien()?.id === p.id ? 'border-primary bg-primary/10' : 'border-base-300 hover:bg-base-200'">
                  <b>{{ p.nama }}</b> · {{ p.rm }} · @if (p.belumLengkap) { <span class="badge badge-xs badge-warning">data belum lengkap</span> } @else { NIK {{ p.nik }} }</button></li>
              }
            </ul>
            <p class="text-xs text-base-content/60 mt-1">Belum pernah terdaftar? Pakai tab <b>Pasien baru (darurat)</b>: tolong dulu, data lengkap menyusul.</p>
          } @else {
            <!-- Pasien belum pernah terdaftar: cukup data minimal, NIK/HP dilengkapi petugas pendaftaran belakangan -->
            <div class="grid sm:grid-cols-3 gap-3">
              <label class="block sm:col-span-3">
                <span class="block text-sm font-semibold mb-1.5">Nama pasien</span>
                <input class="input w-full" name="namaDarurat" maxlength="150" [(ngModel)]="dar.nama" [disabled]="dar.tanpaIdentitas"
                  [placeholder]="dar.tanpaIdentitas ? 'Otomatis: ' + (dar.jk === 'P' ? 'Ny. X' : 'Tn. X') + ' (tanggal jam)' : 'Nama sesuai keterangan pasien/pengantar'" />
                <label class="flex items-center gap-2 text-sm mt-1.5 cursor-pointer w-fit">
                  <input type="checkbox" class="checkbox checkbox-sm" name="tanpaIdentitas" [(ngModel)]="dar.tanpaIdentitas" /> Tanpa identitas (tidak sadar / tidak ada pengantar)
                </label>
              </label>
              <label class="block">
                <span class="block text-sm font-semibold mb-1.5">Jenis kelamin<span class="text-error"> *</span></span>
                <select class="select w-full" name="jkDarurat" [(ngModel)]="dar.jk">
                  <option value="">Pilih</option><option value="L">Laki-laki</option><option value="P">Perempuan</option>
                </select>
              </label>
              <label class="block">
                <span class="block text-sm font-semibold mb-1.5">Perkiraan umur (tahun)<span class="text-error"> *</span></span>
                <input type="number" class="input w-full" name="umurDarurat" min="0" max="120" [(ngModel)]="dar.umur" />
              </label>
            </div>
            <p class="text-xs text-base-content/60 mt-2">NIK, nomor HP, dan tanggal lahir asli dilengkapi petugas pendaftaran lewat <b>Ubah data pasien</b>. Pasien ini akan muncul sebagai pengingat di menu Pendaftaran.</p>
          }
          <form class="grid sm:grid-cols-2 gap-3 mt-4" (ngSubmit)="daftarIgd()" novalidate>
            <label class="block"><span class="block text-sm font-semibold mb-1.5">Penjamin</span>
              <select class="select w-full" name="penjamin" [(ngModel)]="baru.penjamin">@for (p of penjamin; track p) { <option [value]="p">{{ p }}</option> }</select></label>
            <label class="block"><span class="block text-sm font-semibold mb-1.5">Cara datang</span>
              <select class="select w-full" name="cara" [(ngModel)]="baru.caraDatang">@for (c of caraDatang; track c) { <option [value]="c">{{ c }}</option> }</select></label>
            <label class="block sm:col-span-2"><span class="block text-sm font-semibold mb-1.5">Keluhan utama<span class="text-error"> *</span></span>
              <textarea class="textarea w-full" rows="2" name="keluhan" maxlength="500" [(ngModel)]="baru.keluhanUtama"></textarea></label>
            @if (galat()) { <p class="text-error text-sm sm:col-span-2">{{ galat() }}</p> }
            @if (darurat()) {
              <button class="btn btn-error sm:col-span-2" [disabled]="proses()">Daftarkan pasien baru ke IGD</button>
            } @else {
              <button class="btn btn-error sm:col-span-2" [disabled]="!pasien() || proses()">Daftarkan ke IGD{{ pasien() ? ' · ' + pasien()!.nama : '' }}</button>
            }
          </form>
        } @else if (terpilih(); as g) {
          <div class="flex flex-wrap justify-between gap-3 pb-3 mb-4 border-b border-base-300">
            <div>
              <p class="text-xl font-extrabold">{{ g.nama }}</p>
              @if (g.pasienBelumLengkap) { <span class="badge badge-sm badge-warning">Data belum lengkap · lengkapi di Pendaftaran</span> }
              <p class="text-sm text-base-content/70">{{ g.rm }} · {{ g.penjamin }} · datang {{ jam(g.datang) }}@if (g.caraDatang) { · {{ g.caraDatang }} }</p>
              @if (punyaAlergi(g.alergi)) { <p class="text-sm text-error font-semibold">⚠ Alergi: {{ g.alergi }}</p> }
              @else if (g.alergi === 'Tidak ada') { <p class="text-xs text-base-content/60">Tidak ada alergi</p> }
              @else { <p class="text-xs text-warning font-semibold">Alergi belum ditanyakan</p> }
            </div>
            <div class="text-right">
              <p class="text-2xl font-extrabold tabular-nums">{{ g.nomor }}</p>
              <span class="badge" [class]="kelasTriase(g.triase)">{{ g.triase ?? 'Belum triase' }}</span>
              <p class="text-xs mt-1">{{ statusIgd[g.status] }}</p>
            </div>
          </div>
          <p class="text-sm mb-4"><b>Keluhan utama:</b> {{ g.keluhanUtama }}</p>

          @if (medis()) {
            <div class="grid sm:grid-cols-2 gap-2 mb-4">
              <app-riwayat-berobat [pasienId]="g.pasienId" />
              <app-informed-consent konteks="IGD" [refId]="g.id" [bolehTambah]="g.status !== 'SELESAI'" />
            </div>
          }

          <!-- Triase -->
          <h3 class="font-extrabold">Triase dan tanda vital @if (auth.lihatKlinis()) { <span class="badge badge-xs badge-info badge-soft align-middle ml-1">Mode lihat saja</span> }</h3>
          @if (bisaUbah(g) && (punya('Perawat') || punya('Dokter'))) {
            <div class="flex flex-wrap gap-2 mt-2">
              @for (t of triase; track t.kode) {
                <button type="button" class="btn btn-sm border-2" [class]="t.kelas" [class.ring-4]="tri.triase === t.kode" [class.ring-primary]="tri.triase === t.kode"
                  (click)="tri.triase = t.kode" [title]="t.arti">{{ t.label }}</button>
              }
            </div>
            <div class="grid grid-cols-3 sm:grid-cols-6 gap-2 mt-2">
              <input class="input input-sm" name="tensi" placeholder="Tensi" [(ngModel)]="tri.tensi" />
              <input class="input input-sm" name="nadi" placeholder="Nadi" [(ngModel)]="tri.nadi" />
              <input class="input input-sm" name="napas" placeholder="Napas" [(ngModel)]="tri.napas" />
              <input class="input input-sm" name="suhu" placeholder="Suhu" [(ngModel)]="tri.suhu" />
              <input class="input input-sm" name="spo2" placeholder="SpO2" [(ngModel)]="tri.spO2" />
              <input class="input input-sm" name="gcs" placeholder="GCS" [(ngModel)]="tri.gcs" />
            </div>
            <!-- Alergi disimpan ke data pasien. Boleh dikosongkan bila pasien tidak sadar / belum bisa ditanya. -->
            <input class="input input-sm w-full mt-2" name="alergiIgd" maxlength="200" list="pilihan-alergi"
              placeholder="Alergi obat/makanan: tulis 'Tidak ada' atau nama alerginya (kosongkan bila belum bisa ditanya)" [(ngModel)]="tri.alergi" />
            <datalist id="pilihan-alergi"><option value="Tidak ada"></option></datalist>
            <button type="button" class="btn btn-sm btn-primary mt-2" [disabled]="!tri.triase || proses()" (click)="simpanTriase(g)">Simpan triase</button>
          } @else {
            <p class="text-sm mt-1">Tensi {{ g.tensi ?? '-' }} · Nadi {{ g.nadi ?? '-' }} · Napas {{ g.napas ?? '-' }} · Suhu {{ g.suhu ?? '-' }} · SpO2 {{ g.spO2 ?? '-' }} · GCS {{ g.gcs ?? '-' }}</p>
          }

          <!-- Catatan keperawatan dan observasi: berwaktu, bisa berkali-kali selama pasien di IGD -->
          @if (medis()) {
            <h3 class="font-extrabold mt-5">Observasi dan tindakan keperawatan @if (auth.lihatKlinis()) { <span class="badge badge-xs badge-info badge-soft align-middle ml-1">Mode lihat saja</span> }</h3>
            @if (catatan().length) {
              <div class="overflow-x-auto mt-2">
                <table class="table table-xs">
                  <thead><tr><th>Jam</th><th>Tanda vital</th><th>Tindakan / keterangan</th><th>Oleh</th></tr></thead>
                  <tbody>
                    @for (c of catatan(); track c.id) {
                      <tr>
                        <td class="tabular-nums whitespace-nowrap">{{ jamSaja(c.waktu) }}</td>
                        <td class="text-xs">{{ ringkasVital(c) || '-' }}</td>
                        <td class="text-xs">@if (c.tindakan) { <b>{{ c.tindakan }}</b> }@if (c.tindakan && c.keterangan) {<br>}{{ c.keterangan }}</td>
                        <td class="text-xs whitespace-nowrap">{{ c.olehNama }}<span class="block text-base-content/60">{{ c.profesi }}</span></td>
                      </tr>
                    }
                  </tbody>
                </table>
              </div>
            } @else {
              <p class="text-sm text-base-content/60 mt-1">Belum ada catatan observasi.</p>
            }
            @if (g.status !== 'SELESAI' && tenagaKesehatan()) {
              <div class="rounded-box border border-base-300 p-3 mt-2">
                <div class="grid grid-cols-3 sm:grid-cols-6 gap-2">
                  <input class="input input-sm" name="obsTensi" placeholder="Tensi" maxlength="20" [(ngModel)]="obs.tensi" />
                  <input class="input input-sm" name="obsNadi" placeholder="Nadi" maxlength="20" [(ngModel)]="obs.nadi" />
                  <input class="input input-sm" name="obsNapas" placeholder="Napas" maxlength="20" [(ngModel)]="obs.napas" />
                  <input class="input input-sm" name="obsSuhu" placeholder="Suhu" maxlength="20" [(ngModel)]="obs.suhu" />
                  <input class="input input-sm" name="obsSpo2" placeholder="SpO2" maxlength="20" [(ngModel)]="obs.spO2" />
                  <input class="input input-sm" name="obsGcs" placeholder="GCS" maxlength="20" [(ngModel)]="obs.gcs" />
                </div>
                <div class="grid sm:grid-cols-2 gap-2 mt-2">
                  <input class="input input-sm" name="obsTindakan" list="tindakan-keperawatan" maxlength="500" placeholder="Tindakan (mis. pasang infus RL 20 tpm)" [(ngModel)]="obs.tindakan" />
                  <input class="input input-sm" name="obsKeterangan" maxlength="1000" placeholder="Keterangan / respons pasien" [(ngModel)]="obs.keterangan" />
                </div>
                <datalist id="tindakan-keperawatan">@for (t of tindakanKeperawatan; track t) { <option [value]="t"></option> }</datalist>
                <button type="button" class="btn btn-sm btn-primary btn-outline mt-2" [disabled]="proses()" (click)="simpanCatatan(g)">Simpan catatan</button>
                <span class="text-xs text-base-content/60 ml-2">Jam dan nama pencatat terisi otomatis.</span>
              </div>
            }
          }

          <!-- Penanganan dokter -->
          <h3 class="font-extrabold mt-5">Penanganan dokter @if (auth.lihatKlinis()) { <span class="badge badge-xs badge-info badge-soft align-middle ml-1">Mode lihat saja</span> }</h3>
          @if (bisaUbah(g) && punya('Dokter')) {
            <div class="grid sm:grid-cols-2 gap-2 mt-2">
              <select class="select select-sm" name="dokter" [(ngModel)]="pen.dokterId">
                <option [ngValue]="null">Dokter jaga (pilih)</option>
                @for (d of klinik.dokterUnik(); track d.id) { <option [ngValue]="d.id">{{ d.nama }}</option> }
              </select>
              <input class="input input-sm" name="dx" list="daftar-icd" maxlength="200" placeholder="Diagnosis kerja (ICD-10 atau teks)" [(ngModel)]="pen.diagnosisKerja" />
              <datalist id="daftar-icd">@for (d of icd10; track d.kode) { <option [value]="d.kode + ' · ' + d.nama"></option> }</datalist>
              <textarea class="textarea textarea-sm sm:col-span-2" rows="2" name="anamnesis" maxlength="1000" placeholder="Anamnesis & pemeriksaan" [(ngModel)]="pen.anamnesis"></textarea>
              <textarea class="textarea textarea-sm" rows="2" name="tindakan" maxlength="1000" placeholder="Tindakan (mis. pasang infus, heacting)" [(ngModel)]="pen.tindakan"></textarea>
              <textarea class="textarea textarea-sm" rows="2" name="terapi" maxlength="1000" placeholder="Terapi / obat" [(ngModel)]="pen.terapi"></textarea>
            </div>
            <button type="button" class="btn btn-sm btn-primary btn-outline mt-2" [disabled]="proses()" (click)="simpanPenanganan(g)">Simpan penanganan</button>

            <h3 class="font-extrabold mt-5">Disposisi</h3>
            <div class="grid sm:grid-cols-3 gap-2 mt-2">
              <select class="select select-sm" name="disposisi" [(ngModel)]="dis.disposisi">@for (d of disposisi; track d.kode) { <option [value]="d.kode">{{ d.label }}</option> }</select>
              @if (dis.disposisi === 'RAWAT_INAP') {
                <select class="select select-sm" name="kamar" [(ngModel)]="dis.kamarId">
                  <option [ngValue]="null">Pilih kamar</option>
                  @for (k of kamar(); track k.id) { <option [ngValue]="k.id" [disabled]="k.terisi >= k.jumlahBed">{{ k.nama }} ({{ k.jumlahBed - k.terisi }} bed kosong)</option> }
                </select>
                <!-- Penjamin rawat inap: default penjamin IGD, bisa diganti ke penjamin lain milik pasien -->
                <div class="sm:col-span-2"><span class="block text-xs font-semibold mb-1">Penjamin rawat inap</span>
                  <app-pilih-penjamin [pasienId]="g.pasienId" [bawaan]="g.penjamin" (pilihan)="dis.penjaminPasienId = $event.id; dis.penjaminKategori = $event.kategori" /></div>
              }
              <input class="input input-sm" [class.sm:col-span-2]="dis.disposisi !== 'RAWAT_INAP'" name="catatanDis" maxlength="500" placeholder="Catatan (mis. RS tujuan rujukan)" [(ngModel)]="dis.catatan" />
            </div>
            <button type="button" class="btn btn-sm btn-error mt-2" [disabled]="proses()" (click)="tetapkanDisposisi(g)">Tetapkan disposisi</button>
          } @else {
            <div class="text-sm mt-1 space-y-0.5">
              <p><b>Dokter:</b> {{ g.dokter ?? '-' }} · <b>Diagnosis kerja:</b> {{ g.diagnosisKerja ?? '-' }}</p>
              @if (g.anamnesis) { <p><b>Anamnesis:</b> {{ g.anamnesis }}</p> }
              @if (g.tindakan) { <p><b>Tindakan:</b> {{ g.tindakan }}</p> }
              @if (g.terapi) { <p><b>Terapi:</b> {{ g.terapi }}</p> }
              @if (g.disposisi) { <p><b>Disposisi:</b> {{ labelDisposisi(g.disposisi) }}@if (g.catatanDisposisi) { · {{ g.catatanDisposisi }} }</p> }
            </div>
          }

          <!-- Resep obat IGD: dokter meminta, farmasi menyerahkan, masuk tagihan -->
          @if (medis() || punya('Kasir')) {
            <app-resep-layanan konteks="IGD" [refId]="g.id" [alergi]="g.alergi" [aktif]="g.status !== 'SELESAI'" [tampilHarga]="punya('Kasir')"
              (berubah)="obatIgd.set($event); versiTagihan.set(versiTagihan() + 1)" />
            <app-tindakan-layanan konteks="IGD" [refId]="g.id" [aktif]="g.status !== 'SELESAI'" [tampilHarga]="punya('Kasir')" (berubah)="versiTagihan.set(versiTagihan() + 1)" />
            <app-lab-layanan konteks="IGD" [refId]="g.id" [aktif]="g.status !== 'SELESAI'" [tampilHarga]="punya('Kasir')" (berubah)="versiTagihan.set(versiTagihan() + 1)" />
            <div class="mt-4"><app-tagihan-layanan konteks="IGD" [refId]="g.id" [versi]="versiTagihan()" [judul]="g.status === 'SELESAI' ? 'Rincian tagihan IGD' : 'Tagihan IGD berjalan'"
              [bolehPindah]="punya('Kasir') && g.status !== 'SELESAI'" (berubah)="tagihanIgd.set($event)" /></div>
          }

          <!-- Kasir -->
          @if (g.status === 'MENUNGGU_BAYAR' || g.status === 'SELESAI') {
            <div class="rounded-box bg-base-200 p-3 mt-5 text-sm">
              <p class="font-bold">Penjamin IGD: {{ g.namaPenjamin ?? g.penjamin }} · dibayar pasien {{ rupiah(tagihanIgd()?.totalPasien ?? 0) }}</p>
              @if (g.status !== 'SELESAI' && obatIgd().menunggu > 0) {
                <p class="text-warning font-semibold">{{ obatIgd().menunggu }} obat masih menunggu farmasi. Pembayaran bisa dicatat setelah obat diserahkan atau dibatalkan.</p>
              }
              @if (g.status === 'SELESAI') {
                <p class="text-success font-semibold">Lunas · {{ g.metodeBayar }} · dibayar pasien {{ rupiah(g.dibayarPasien) }}</p>
                @if (punya('Kasir')) { <button type="button" class="btn btn-xs btn-outline mt-1" (click)="router.navigate(['/staff/cetak/struk-klinik', 'IGD', g.id])">Struk</button> }
              } @else if (punya('Kasir')) {
                @if ((tagihanIgd()?.totalPasien ?? 0) > 0) { <div class="mt-2"><app-split-bayar [total]="tagihanIgd()!.totalPasien" (berubah)="splitIgd.set($event)" /></div> }
                <div class="flex gap-2 mt-2">
                  <button type="button" class="btn btn-sm btn-primary" [disabled]="proses() || ((tagihanIgd()?.totalPasien ?? 0) > 0 && !splitIgd()?.valid)" (click)="bayar(g)">Catat pembayaran</button>
                </div>
              } @else { <p class="text-base-content/70">Menunggu pembayaran di kasir.</p> }
            </div>
          }
          @if (galat()) { <p role="alert" class="text-error text-sm font-semibold mt-3">{{ galat() }}</p> }
        } @else {
          <app-kosong judul="Pilih pasien IGD" sub="Pasien dengan triase merah selalu tampil paling atas." />
        }
      </section>
    </div>
  `,
})
export class IgdPage {
  protected readonly klinik = inject(Klinik);
  private readonly api = inject(Api);
  protected readonly auth = inject(Auth);
  protected readonly ikon = { Plus, Search };
  protected readonly triase = TRIASE;
  protected readonly disposisi = DISPOSISI;
  protected readonly statusIgd = STATUS_IGD;
  protected readonly penjamin = PENJAMIN_LAYANAN;
  protected readonly metodeBayar = METODE_BAYAR;
  protected readonly caraDatang = CARA_DATANG;
  protected readonly icd10 = ICD10;
  protected readonly jam = jamTanggal;

  protected readonly daftar = signal<Igd[]>([]);
  protected readonly kamar = signal<Kamar[]>([]);
  protected readonly pilih = signal<number | null>(null);
  protected readonly modeDaftar = signal(false);
  protected readonly proses = signal(false);
  protected readonly galat = signal('');
  protected readonly aktif = computed(() => this.daftar().filter((g) => g.status !== 'SELESAI'));
  protected readonly terpilih = computed<Igd | null>(() => this.daftar().find((g) => g.id === this.pilih()) ?? this.aktif()[0] ?? null);
  protected readonly medis = computed(() => this.punya('Dokter') || this.punya('Perawat') || this.punya('KepalaKlinik'));

  // Pendaftaran cepat
  protected readonly cari = signal('');
  protected readonly hasilCari = signal<Pasien[]>([]);
  protected readonly pasien = signal<Pasien | null>(null);
  protected baru = { penjamin: 'Umum', caraDatang: CARA_DATANG[0], keluhanUtama: '' };
  /** Tab "Pasien baru (darurat)": pasien belum pernah terdaftar, cukup data minimal. */
  protected readonly darurat = signal(false);
  protected dar = this.darKosong();

  // Form kerja (diisi ulang setiap pasien terpilih berganti)
  protected tri: { triase: Triase | null; tensi: string; nadi: string; napas: string; suhu: string; spO2: string; gcs: string; alergi: string } = this.triKosong();
  protected readonly punyaAlergi = punyaAlergi;
  protected pen = { dokterId: null as number | null, anamnesis: '', tindakan: '', terapi: '', diagnosisKerja: '' };
  protected dis = { disposisi: 'PULANG', kamarId: null as number | null, catatan: '', penjaminPasienId: null as number | null, penjaminKategori: null as string | null };
  /** Rincian tagihan IGD terbaru (per penjamin) untuk kasir: total yang dibayar pasien sendiri. */
  protected readonly tagihanIgd = signal<RincianTagihan | null>(null);
  protected readonly router = inject(Router);
  protected readonly splitIgd = signal<HasilSplitBayar | null>(null);
  protected metode = METODE_BAYAR[0];
  private idForm: number | null = null;

  constructor() {
    this.muat();
    this.muatKamar();
    const t = setInterval(() => this.muat(), 5000);
    inject(DestroyRef).onDestroy(() => clearInterval(t));
    effect(() => {
      const g = this.terpilih();
      if (!g || g.id === this.idForm) return;
      this.idForm = g.id;
      this.isiForm(g);
    });
    effect((onCleanup) => {
      const kata = this.cari().trim();
      if (!this.modeDaftar()) return;
      const t2 = setTimeout(() => this.api.get<Pasien[]>(`/pasien?cari=${encodeURIComponent(kata)}`).then((d) => this.hasilCari.set(d)).catch(() => {}), 250);
      onCleanup(() => clearTimeout(t2));
    });
  }

  /** Boleh mengerjakan tugas peran ini (kepala klinik boleh semua kecuali tugas dokter). */
  protected punya(peran: string) { return this.auth.bisa(peran); }
  /** Catatan observasi (catatan klinis) hanya diisi perawat dan dokter yang merawat, bukan kepala klinik. */
  protected tenagaKesehatan() { return (this.auth.user()?.roles ?? []).some((r) => r === 'Perawat' || r === 'Dokter'); }
  protected bisaUbah(g: Igd) { return g.status === 'TRIASE' || g.status === 'PENANGANAN'; }
  protected kelasTriase(t: string | null) { return TRIASE.find((x) => x.kode === t)?.kelas ?? 'bg-base-300'; }
  protected labelDisposisi(k: string) { return DISPOSISI.find((d) => d.kode === k)?.label ?? k; }
  protected rupiah(n: number) { return 'Rp' + n.toLocaleString('id-ID'); }

  private darKosong() { return { nama: '', tanpaIdentitas: false, jk: '', umur: null as number | null }; }
  /** Ringkasan resep IGD pasien terpilih (dari komponen resep): total obat diserahkan dan yang masih menunggu farmasi. */
  protected readonly obatIgd = signal({ total: 0, menunggu: 0 });
  protected readonly versiTagihan = signal(0);

  // Catatan observasi dan tindakan keperawatan pasien terpilih.
  protected readonly catatan = signal<CatatanIgd[]>([]);
  protected obs = this.obsKosong();
  protected readonly tindakanKeperawatan = [
    'Pasang infus', 'Beri oksigen nasal kanul', 'Beri oksigen masker', 'Pasang kateter urin', 'Pasang NGT', 'Rawat luka / balut',
    'Hecting (asistensi)', 'Injeksi (sesuai instruksi dokter)', 'Nebulizer', 'Suction', 'Pasang bidai / spalk', 'Kompres', 'Observasi tanda vital',
  ];
  private obsKosong() { return { tensi: '', nadi: '', napas: '', suhu: '', spO2: '', gcs: '', tindakan: '', keterangan: '' }; }

  private async muatCatatan(id: number) {
    try {
      const d = await this.api.get<CatatanIgd[]>(`/igd/${id}/catatan`);
      if (this.terpilih()?.id === id) this.catatan.set(d);
    } catch { this.catatan.set([]); }
  }

  protected simpanCatatan(g: Igd) {
    return this.jalankan(async () => {
      this.catatan.set(await this.api.post<CatatanIgd[]>(`/igd/${g.id}/catatan`, this.obs));
      this.obs = this.obsKosong();
    }, 'Catatan observasi tersimpan.');
  }

  protected jamSaja(iso: string) { return new Date(iso).toLocaleTimeString('id-ID', { hour: '2-digit', minute: '2-digit' }); }
  protected ringkasVital(c: CatatanIgd) {
    return [c.tensi && `TD ${c.tensi}`, c.nadi && `N ${c.nadi}`, c.napas && `RR ${c.napas}`, c.suhu && `S ${c.suhu}`, c.spO2 && `SpO2 ${c.spO2}`, c.gcs && `GCS ${c.gcs}`]
      .filter(Boolean).join(' · ');
  }

  private triKosong() { return { triase: null, tensi: '', nadi: '', napas: '', suhu: '', spO2: '', gcs: '', alergi: '' }; }
  private isiForm(g: Igd) {
    this.tri = { triase: g.triase, tensi: g.tensi ?? '', nadi: g.nadi ?? '', napas: g.napas ?? '', suhu: g.suhu ?? '', spO2: g.spO2 ?? '', gcs: g.gcs ?? '', alergi: g.alergi ?? '' };
    this.pen = { dokterId: g.dokterId, anamnesis: g.anamnesis ?? '', tindakan: g.tindakan ?? '', terapi: g.terapi ?? '', diagnosisKerja: g.diagnosisKerja ?? '' };
    this.dis = { disposisi: 'PULANG', kamarId: null, catatan: '', penjaminPasienId: null, penjaminKategori: null };
    this.obs = this.obsKosong();
    this.catatan.set([]);
    if (this.medis()) this.muatCatatan(g.id);
    this.galat.set('');
  }

  private async muat() {
    try { this.daftar.set(await this.api.get<Igd[]>('/igd')); } catch { /* dicoba lagi */ }
  }

  protected bukaDaftar() {
    this.modeDaftar.set(true);
    this.pasien.set(null);
    this.darurat.set(false);
    this.dar = this.darKosong();
    this.baru = { penjamin: 'Umum', caraDatang: CARA_DATANG[0], keluhanUtama: '' };
    this.galat.set('');
  }

  private async jalankan(aksi: () => Promise<Igd | void>, pesan: string) {
    this.proses.set(true);
    this.galat.set('');
    try {
      const hasil = await aksi();
      await this.muat();
      if (hasil) { this.pilih.set(hasil.id); this.idForm = null; }
      this.klinik.beriTahu(pesan);
    } catch (e) { this.galat.set(e instanceof ApiError ? e.message : 'Perintah gagal.'); }
    finally { this.proses.set(false); }
  }

  protected daftarIgd() {
    if (!this.baru.keluhanUtama.trim()) return this.galat.set('Isi keluhan utama.');
    if (this.darurat()) return this.daftarDarurat();
    const p = this.pasien()!;
    return this.jalankan(async () => {
      const g = await this.api.post<Igd>('/igd', { pasienId: p.id, ...this.baru });
      this.modeDaftar.set(false);
      return g;
    }, `${p.nama} terdaftar di IGD.`);
  }

  /** Pasien belum pernah terdaftar: buat data pasien minimal + kunjungan IGD dalam satu langkah. */
  private daftarDarurat() {
    const d = this.dar;
    if (!d.jk) return this.galat.set('Pilih jenis kelamin.');
    if (d.umur === null || d.umur < 0 || d.umur > 120) return this.galat.set('Isi perkiraan umur (0 sampai 120 tahun).');
    if (!d.tanpaIdentitas && d.nama.trim().length < 3) return this.galat.set('Isi nama pasien, atau centang "Tanpa identitas".');
    return this.jalankan(async () => {
      const g = await this.api.post<Igd>('/igd/darurat', {
        nama: d.tanpaIdentitas ? null : d.nama.trim(), jenisKelamin: d.jk, perkiraanUmur: d.umur, ...this.baru,
      });
      this.modeDaftar.set(false);
      return g;
    }, 'Pasien baru terdaftar di IGD. Data lengkapnya menyusul di menu Pendaftaran.');
  }

  protected simpanTriase(g: Igd) {
    return this.jalankan(() => this.api.put<Igd>(`/igd/${g.id}/triase`, this.tri), `Triase ${g.nomor} tersimpan.`);
  }

  protected simpanPenanganan(g: Igd) {
    return this.jalankan(() => this.api.put<Igd>(`/igd/${g.id}/penanganan`, this.pen), `Penanganan ${g.nomor} tersimpan.`);
  }

  protected async tetapkanDisposisi(g: Igd) {
    if (this.dis.disposisi === 'RAWAT_INAP' && !this.kamar().length) await this.muatKamar();
    if (this.dis.disposisi === 'RAWAT_INAP' && !this.dis.kamarId) { await this.muatKamar(); return this.galat.set('Pilih kamar rawat inap.'); }
    // Simpan isian penanganan terakhir dulu supaya diagnosis kerja ikut tersimpan.
    return this.jalankan(async () => {
      await this.api.put<Igd>(`/igd/${g.id}/penanganan`, this.pen);
      return this.api.post<Igd>(`/igd/${g.id}/disposisi`, this.dis);
    }, `Disposisi ${g.nomor}: ${this.labelDisposisi(this.dis.disposisi)}.`);
  }

  protected async bayar(g: Igd) {
    const pembayaran = (this.tagihanIgd()?.totalPasien ?? 0) > 0 ? this.splitIgd()?.baris ?? null : null;
    await this.jalankan(() => this.api.post<Igd>(`/igd/${g.id}/bayar`, { metode: 'Tunai', pembayaran }), `Pembayaran IGD ${g.nomor} tercatat.`);
    // Lunas → struk langsung tampil (cetak otomatis sesuai pengaturan printer; QR penilaian di bawah struk).
    if (!this.galat()) this.router.navigate(['/staff/cetak/struk-klinik', 'IGD', g.id]);
  }

  private async muatKamar() {
    try { this.kamar.set(await this.api.get<Kamar[]>('/rawat-inap/kamar')); } catch { /* biarkan */ }
  }
}
