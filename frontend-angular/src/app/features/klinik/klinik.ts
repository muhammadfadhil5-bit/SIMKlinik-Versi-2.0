import { Component, computed, effect, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import {
  ArrowDown, ArrowLeft, ArrowRight, Baby, BedDouble, CalendarDays, Check, ClipboardPlus, Clock, FlaskConical,
  HeartPulse, LucideAngularModule, LucideIconData, MapPin, Phone, Pill, Smile, Stethoscope, Ticket, Wallet,
} from 'lucide-angular';
import { inisial, isoLokal, rupiah } from '../../core/format';
import { pakaiDataCabang, pakaiPapan } from '../../core/klinik';
import { Cabang } from '../../data/cabang';
import { PAKET } from '../../data/portal';
import { Logo } from '../../shared/logo';
import { KeAtas, Muncul } from '../../shared/interaksi';
import { MenuHp, TautanMenu } from '../../shared/menu-hp';
import { StatusPoli } from '../../shared/status-poli';
import { BookingModal, IsiAwalJanji } from './booking-modal';
import { HeroAlur } from './hero-alur';

// Halaman satu cabang klinik yang sudah terhubung ke API (poli, dokter, antrean, booking).

const IKON_POLI: Record<string, LucideIconData> = { UMUM: Stethoscope, GIGI: Smile, KIA: Baby };

const tanggalKe = (tambah: number) => {
  const d = new Date();
  d.setDate(d.getDate() + tambah);
  return isoLokal(d);
};

@Component({
  selector: 'app-halaman-klinik',
  imports: [FormsModule, RouterLink, LucideAngularModule, Logo, StatusPoli, BookingModal, HeroAlur, MenuHp, KeAtas, Muncul],
  templateUrl: './klinik.html',
})
export class HalamanKlinik {
  readonly cabang = input.required<Cabang>();

  /** Poli, dokter, dan booking cabang ini; dimuat ulang otomatis kalau cabangnya berganti. */
  protected readonly klinik = pakaiDataCabang(() => this.cabang().kodeFasilitas);
  protected readonly antrean = pakaiPapan(() => this.cabang().kodeFasilitas);
  protected readonly menu: TautanMenu[] = [
    { label: 'Semua cabang', link: '/', fragment: 'cabang' },
    { label: 'Layanan', link: null, fragment: 'layanan' },
    { label: 'Alur pelayanan', link: null, fragment: 'alur' },
    { label: 'Dokter', link: null, fragment: 'dokter' },
    { label: 'Paket MCU', link: null, fragment: 'paket' },
    { label: 'Cek antrean', link: '/antrean' },
    { label: 'Masuk petugas', link: '/staff/login' },
  ];
  protected readonly ikon = {
    ArrowDown, ArrowLeft, ArrowRight, BedDouble, CalendarDays, Check, ClipboardPlus, Clock, MapPin, Phone, Stethoscope,
  };
  protected readonly paket = PAKET;
  protected readonly rupiah = rupiah;
  protected readonly inisial = inisial;

  protected readonly perjalanan = [
    { ikon: Ticket, judul: 'Pendaftaran', teks: 'Buat janji dari ponsel atau datang ke meja pendaftaran.' },
    { ikon: HeartPulse, judul: 'Triage', teks: 'Perawat memeriksa tanda vital dan keluhan awal.' },
    { ikon: Stethoscope, judul: 'Dokter', teks: 'Dokter memeriksa dan menentukan rencana perawatan.' },
    { ikon: FlaskConical, judul: 'Lab & Radiologi', teks: 'Jika perlu, pemeriksaan penunjang dilakukan lalu kembali ke dokter.' },
    { ikon: Wallet, judul: 'Kasir', teks: 'Tagihan terbentuk otomatis dari layanan yang diterima.' },
    { ikon: Pill, judul: 'Farmasi', teks: 'Obat diserahkan setelah resep diverifikasi.' },
  ];

  protected readonly tanya = computed(() => [
    ['Apakah saya perlu datang lebih awal?', 'Datanglah 15 menit sebelum jadwal agar sempat melakukan check-in di meja pendaftaran.'],
    ['Bagaimana cara memantau antrean?', 'Buka halaman Cek Antrean, pilih klinik ini, lalu masukkan nomor tiket Anda. Status akan berubah mengikuti proses pelayanan di klinik.'],
    ['Apakah klinik menerima BPJS Kesehatan?', 'Ya. Pilih BPJS Kesehatan sebagai penjamin saat membuat janji, lalu bawa kartu peserta saat datang.'],
    this.cabang().rawatInap
      ? ['Bagaimana jika pasien perlu dirawat inap?', 'Dokter akan menyarankan rawat inap bila diperlukan. Petugas pendaftaran membantu proses masuk ruang rawat dan menjelaskan biaya atau penjaminnya.']
      : ['Bagaimana jika pasien perlu dirawat inap?', 'Klinik ini melayani rawat jalan. Jika dokter menyarankan rawat inap, pasien akan dirujuk ke Klinik Utama.'],
    ['Bagaimana jika saya berhalangan hadir?', 'Hubungi klinik sebelum jadwal agar antrean bisa diberikan kepada pasien lain.'],
  ]);

  protected readonly pilihanTanggal = [
    { nilai: tanggalKe(0), label: 'Hari ini' },
    { nilai: tanggalKe(1), label: 'Besok' },
    { nilai: tanggalKe(2), label: 'Lusa' },
  ];

  // Pencarian jadwal di hero
  protected cariPoli: number | null = null;
  protected cariTanggal: string | null = null;

  // Saringan dokter
  protected readonly filterPoli = signal(0);

  // Isi awal form buat janji; null berarti form tertutup.
  protected readonly janji = signal<IsiAwalJanji | null>(null);

  protected readonly poliAktif = computed(() => this.klinik.poli().filter((p) => p.aktif));
  protected readonly dokterTampil = computed(() =>
    this.klinik.dokter().filter((d) => this.filterPoli() === 0 || d.poliId === this.filterPoli()),
  );
  protected readonly menunggu = computed(() => {
    const papan = this.antrean.papan();
    return papan.length ? papan.reduce((total, p) => total + p.menunggu, 0) : null;
  });
  /** Kepuasan pasien cabang ini (agregat dari backend: rating 4–5 ÷ total penilaian × 100). */
  protected readonly kepuasan = signal<{ total: number; puas: number; persen: number | null } | null>(null);
  private readonly muatKepuasan = effect(() => {
    const kode = this.cabang().kodeFasilitas;
    if (!kode) { this.kepuasan.set(null); return; }
    fetch(`/api/penilaian/statistik?fasilitas=${kode}`).then((r) => (r.ok ? r.json() : null)).then((d) => this.kepuasan.set(d)).catch(() => this.kepuasan.set(null));
  });

  protected readonly statistik = computed(() => [
    {
      // Dokter yang praktik hari ini; '-' selama data dokter belum dimuat.
      nilai: this.klinik.dokter().length ? this.klinik.dokter().filter((d) => d.hari.includes(new Date().getDay())).length : '-',
      label: 'Dokter praktik hari ini',
    },
    { nilai: this.poliAktif().length || '-', label: 'Poli aktif' },
    { nilai: this.menunggu() ?? '-', label: 'Antrean menunggu' },
  ]);

  protected ikonPoli(kode: string): LucideIconData {
    return IKON_POLI[kode] ?? ClipboardPlus;
  }

  protected cari() {
    this.janji.set({ poli: this.cariPoli, tanggal: this.cariTanggal });
  }
}
