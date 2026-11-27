import { Component, computed, effect, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { LucideAngularModule, Plus, Search, UserRound } from 'lucide-angular';
import { ApiError } from '../../core/api';
import { Klinik } from '../../core/klinik';
import { KunjunganApi, Pasien } from '../../core/model';
import { PENJAMIN } from '../../data/portal';
import { Kosong, PageHeader } from '../../shared/ui';

const KOSONG = { nama: '', nik: '', tglLahir: '', hp: '' };

@Component({
  selector: 'app-pendaftaran',
  imports: [FormsModule, LucideAngularModule, PageHeader, Kosong],
  templateUrl: './pendaftaran.html',
})
export class Pendaftaran {
  protected readonly klinik = inject(Klinik);
  protected readonly ikon = { Plus, Search, UserRound };
  protected readonly daftarPenjamin = PENJAMIN;

  protected readonly cari = signal('');
  protected readonly hasil = signal<Pasien[]>([]);
  protected readonly memuat = signal(true);
  protected readonly galatCari = signal('');
  protected readonly pilih = signal<Pasien | null>(null);
  protected readonly baru = signal(false);
  protected dataBaru = { ...KOSONG };
  protected readonly galat = signal<Record<string, string>>({});
  protected readonly poliPilihan = signal<number | null>(null);
  protected readonly dokterPilihan = signal<number | null>(null);
  protected penjamin = 'Umum';
  protected keluhan = '';
  protected readonly bukti = signal<KunjunganApi | null>(null);
  protected readonly mengirim = signal(false);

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
  }

  protected pasienBaru() {
    this.baru.set(true);
    this.pilih.set(null);
  }

  protected pilihPasien(p: Pasien) {
    this.pilih.set(p);
    this.baru.set(false);
  }

  protected gantiPoli(id: number) {
    this.poliPilihan.set(id);
    this.dokterPilihan.set(null);
  }

  protected async daftar() {
    if (this.baru()) {
      const d = this.dataBaru;
      const g: Record<string, string> = {};
      if (d.nama.trim().length < 3) g['nama'] = 'Isi nama lengkap.';
      if (!/^\d{16}$/.test(d.nik)) g['nik'] = 'NIK harus 16 digit.';
      if (!d.tglLahir) g['tglLahir'] = 'Pilih tanggal lahir.';
      if (!/^\d{10,13}$/.test(d.hp)) g['hp'] = 'Nomor HP harus 10 sampai 13 digit.';
      this.galat.set(g);
      if (Object.keys(g).length) return;
    }

    this.mengirim.set(true);
    try {
      let p = this.pilih();
      if (this.baru()) {
        try {
          p = await this.klinik.tambahPasien({
            nama: this.dataBaru.nama.trim(), nik: this.dataBaru.nik, tanggalLahir: this.dataBaru.tglLahir, noHp: this.dataBaru.hp,
          });
        } catch (e) {
          if (e instanceof ApiError && e.status === 409) { this.galat.set({ nik: e.message }); return; }
          throw e;
        }
      }
      const k = await this.klinik.tambahKunjungan({
        pasienId: p!.id, poliId: this.poliId()!, dokterId: this.dokterId()!, penjamin: this.penjamin, keluhan: this.keluhan,
      });
      this.bukti.set(k);
      this.pilih.set(null);
      this.baru.set(false);
      this.dataBaru = { ...KOSONG };
      this.keluhan = '';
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
