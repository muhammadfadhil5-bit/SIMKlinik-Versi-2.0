import { Component, OnInit, computed, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { LucideAngularModule, Plus, Trash2 } from 'lucide-angular';
import { Klinik } from '../../core/klinik';
import { ItemResep, Kunjungan, Soap } from '../../core/model';
import { ICD10 } from '../../data/klinik-data';
import { DaftarPasien, InfoPasien, Kosong, PageHeader } from '../../shared/ui';

@Component({
  selector: 'app-form-periksa',
  imports: [FormsModule, LucideAngularModule, InfoPasien],
  templateUrl: './pemeriksaan.html',
})
export class FormPeriksa implements OnInit {
  readonly k = input.required<Kunjungan>();
  protected readonly klinik = inject(Klinik);

  protected readonly ikon = { Plus, Trash2 };
  protected readonly icd10 = ICD10;
  protected readonly pemeriksaanLab = this.klinik.lab;

  protected soap: Soap = { subjektif: '', objektif: '', asesmen: '', rencana: '' };
  protected diagnosis = '';
  protected readonly resep = signal<ItemResep[]>([]);
  protected readonly lab = signal<number[]>([]);
  protected item = { obatId: 0, jumlah: 10, aturan: '3 x 1 sesudah makan' };
  protected readonly galat = signal('');

  protected readonly hasilLab = computed(() => this.k().labOrders.filter((l) => l.valid));
  protected readonly vital = computed(() => {
    const v = this.k().vital;
    return v ? [['Tensi', v.tensi], ['Nadi', v.nadi], ['Suhu', `${v.suhu} °C`], ['Berat', `${v.berat} kg`], ['Alergi', v.alergi]] : [];
  });

  ngOnInit() {
    const k = this.k();
    this.soap = k.soap ? { ...k.soap } : { subjektif: k.keluhan, objektif: '', asesmen: '', rencana: '' };
    this.diagnosis = k.diagnosis ?? '';
    this.resep.set(k.resep);
    this.item.obatId = this.klinik.obat()[0]?.id ?? 0;
  }

  protected tambahObat() {
    const o = this.klinik.obat().find((x) => x.id === Number(this.item.obatId));
    const jumlah = Number(this.item.jumlah);
    if (!o) return;
    if (!jumlah || jumlah < 1) return this.galat.set('Jumlah obat minimal 1.');
    if (jumlah > o.stok) return this.galat.set(`Stok ${o.nama} hanya ${o.stok}.`);
    this.galat.set('');
    this.resep.update((r) => [...r.filter((x) => x.obatId !== o.id), { obatId: o.id, nama: o.nama, jumlah, aturan: this.item.aturan, harga: o.harga }]);
  }

  protected hapusObat(obatId: number) {
    this.resep.update((r) => r.filter((x) => x.obatId !== obatId));
  }

  protected centangLab(id: number, dipilih: boolean) {
    this.lab.update((x) => (dipilih ? [...x, id] : x.filter((y) => y !== id)));
  }

  protected kirimLab() {
    if (!this.lab().length) return this.galat.set('Pilih minimal satu pemeriksaan.');
    const k = this.k();
    const baru = this.klinik.lab().filter((l) => this.lab().includes(l.id))
      .map((l) => ({ id: l.id, nama: l.nama, harga: l.harga, rujukan: l.rujukan ?? '', hasil: '', valid: false }));
    this.klinik.pindahStatus(k.id, 'SUPPORTING_SERVICE',
      { soap: this.soap, diagnosis: this.diagnosis, resep: this.resep(), labOrders: [...k.labOrders, ...baru] },
      `${k.tiket} dikirim ke laboratorium.`);
  }

  protected selesai() {
    if (!this.soap.asesmen.trim() || !this.diagnosis) {
      return this.galat.set('Isi asesmen dan pilih diagnosis sebelum menyelesaikan pemeriksaan.');
    }
    const k = this.k();
    this.klinik.pindahStatus(k.id, 'BILLING', { soap: this.soap, diagnosis: this.diagnosis, resep: this.resep() },
      `${k.tiket} selesai diperiksa, lanjut ke kasir.`);
  }
}

@Component({
  selector: 'app-pemeriksaan',
  imports: [PageHeader, DaftarPasien, Kosong, FormPeriksa],
  template: `
    <app-page-header judul="Pemeriksaan" sub="Isi SOAP, diagnosis, resep, dan order penunjang." />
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
