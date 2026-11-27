import { Component, DestroyRef, ElementRef, afterNextRender, computed, inject, signal, viewChild } from '@angular/core';
import { RouterLink } from '@angular/router';
import {
  ArrowRight, BedDouble, CalendarCheck, Clock, Hospital, LucideAngularModule, MapPin, Phone, Pill, ShieldCheck,
  Smartphone, Stethoscope, Ticket,
} from 'lucide-angular';
import { Klinik, pakaiPapan } from '../../core/klinik';
import { CABANG, Cabang } from '../../data/cabang';
import { Logo } from '../../shared/logo';
import { Angka, KeAtas, Muncul } from '../../shared/interaksi';
import { MenuHp, TautanMenu } from '../../shared/menu-hp';
import { tentukanTingkat } from '../../shared/tingkat-3d';
import type { PetaKantor } from './peta-kantor';

// Beranda jaringan: pengunjung memilih klinik atau apotek, lalu masuk ke halaman cabang.
// Halaman ini publik, jadi hanya menampilkan informasi umum (tanpa data keuangan atau pasien).

// Angka kepuasan pasien belum ada sumber datanya: ini CONTOH, ganti dengan hasil survei asli dari klien.
const PASIEN_PUAS = '98%';

type Filter = 'semua' | Cabang['jenis'];
type Papan = ReturnType<typeof pakaiPapan>;

@Component({
  selector: 'app-beranda',
  imports: [RouterLink, LucideAngularModule, Logo, MenuHp, Angka, KeAtas, Muncul],
  templateUrl: './beranda.html',
})
export class Beranda {
  private readonly klinik = inject(Klinik);

  protected readonly menu: TautanMenu[] = [
    { label: 'Pilih cabang', link: '/', fragment: 'cabang' },
    { label: 'Layanan', link: '/', fragment: 'keunggulan' },
    { label: 'Antrean hari ini', link: '/', fragment: 'antrean' },
    { label: 'Cek tiket antrean', link: '/antrean' },
  ];
  protected readonly ikon = { ArrowRight, BedDouble, Clock, Hospital, MapPin, Phone, Pill, Stethoscope, Ticket };
  protected readonly tahun = new Date().getFullYear();

  protected readonly daftarFilter: { id: Filter; label: string }[] = [
    { id: 'semua', label: 'Semua' },
    { id: 'klinik', label: 'Klinik' },
    { id: 'apotek', label: 'Apotek' },
  ];
  protected readonly filter = signal<Filter>('semua');
  protected readonly semuaCabang = CABANG;
  protected readonly cabangTampil = computed(() =>
    CABANG.filter((c) => this.filter() === 'semua' || c.jenis === this.filter()),
  );

  protected readonly statistik = computed(() => {
    const spesialis = this.klinik.dokter().filter((d) => d.spesialisasi?.startsWith('Spesialis')).length;
    return [
      { nilai: spesialis || '-', label: 'Dokter spesialis' },
      { nilai: PASIEN_PUAS, label: 'Pasien puas' },
      { nilai: '24 jam', label: 'IGD & rawat inap' },
    ];
  });

  /** Cabang klinik untuk bagian "Antrean hari ini" (apotek tidak memakai antrean). */
  protected readonly cabangKlinik = CABANG.filter((c) => c.jenis === 'klinik');

  /** Papan antrean tiap cabang yang sudah punya data antrean, diperbarui otomatis. */
  protected readonly antreanCabang: Record<string, Papan> = Object.fromEntries(
    this.cabangKlinik.filter((c) => c.kodeFasilitas).map((c) => [c.kode, pakaiPapan(c.kodeFasilitas)]),
  );

  /** Cabang yang dipilih pengunjung di bagian antrean: 'semua' atau kode cabang. */
  protected readonly pilihAntrean = signal('semua');
  protected readonly antreanTampil = computed(() =>
    this.cabangKlinik.filter((c) => this.pilihAntrean() === 'semua' || c.kode === this.pilihAntrean()),
  );

  protected menunggu(kode: string): number {
    return this.antreanCabang[kode]?.papan().reduce((total, p) => total + p.menunggu, 0) ?? 0;
  }

  /** Angka urut dari nomor antrean, misalnya "A-007" menjadi 7. */
  protected urutan(nomor: string | null): number {
    return nomor ? Number(nomor.split('-')[1]) || 0 : 0;
  }

  protected readonly keunggulan = [
    { ikon: MapPin, judul: 'Dekat dari rumah', teks: 'Klinik dan apotek kami berada di beberapa lokasi. Pilih cabang yang paling mudah Anda jangkau.' },
    { ikon: CalendarCheck, judul: 'Janji temu online', teks: 'Pilih poli, dokter, dan jam praktik dari ponsel, tanpa perlu antre lama di meja pendaftaran.' },
    { ikon: Smartphone, judul: 'Antrean dari ponsel', teks: 'Pantau nomor yang sedang dilayani, lalu datang saat giliran Anda sudah dekat.' },
    { ikon: ShieldCheck, judul: 'BPJS dan asuransi', teks: 'Klinik kami melayani peserta BPJS Kesehatan dan pasien dengan asuransi swasta.' },
  ];

  protected readonly tanya = [
    ['Apa perbedaan Klinik Utama dan Klinik Pratama?', 'Klinik Utama melayani rawat jalan dan rawat inap, termasuk dokter spesialis kandungan dan anak. Klinik Pratama melayani rawat jalan dengan dokter umum, dokter gigi, dan layanan ibu dan anak, tanpa rawat inap.'],
    ['Apakah saya bisa datang tanpa janji temu?', 'Bisa. Pasien yang datang langsung tetap dilayani sesuai urutan antrean. Janji temu online membantu Anda mendapatkan jam yang lebih pasti.'],
    ['Dokumen apa yang perlu dibawa?', 'Bawa KTP atau kartu identitas lain. Peserta BPJS Kesehatan dan asuransi swasta juga membawa kartu kepesertaan.'],
    ['Apakah obat dari dokter klinik harus ditebus di apotek?', 'Tidak. Setiap klinik memiliki farmasi sendiri, sehingga obat dari dokter bisa langsung diambil di klinik tempat Anda berobat.'],
    ['Bagaimana cara memantau antrean?', 'Buka halaman Cek Antrean lalu masukkan nomor tiket Anda. Status akan berubah mengikuti proses pelayanan di klinik.'],
  ];

  // ---- Hero 3D: Kantor Pusat SIMKlinik yang hidup (lihat peta-kantor.ts) ----
  // Poster tampil seketika; scene 3D dimuat saat browser senggang lalu memudar masuk setelah model siap.
  // Perangkat lemah / hemat data / "kurangi gerakan" cukup melihat poster.
  protected readonly tingkat = tentukanTingkat();
  protected readonly siap3d = signal(false);
  private readonly kanvas = viewChild<ElementRef<HTMLCanvasElement>>('kanvas');
  private peta: PetaKantor | null = null;

  constructor() {
    this.klinik.muat();
    if (this.tingkat === '2d') return;
    const layarLebar = matchMedia('(min-width: 1024px)');
    let terlihat = true;
    const aturAktif = () => this.peta?.setAktif(terlihat && !document.hidden);
    const amati = new IntersectionObserver(([e]) => { terlihat = e.isIntersecting; aturAktif(); });
    const saatLebar = () => this.peta?.setGeserTeks(layarLebar.matches);
    document.addEventListener('visibilitychange', aturAktif);
    layarLebar.addEventListener('change', saatLebar);

    afterNextRender(() => {
      const kanvas = this.kanvas()?.nativeElement;
      if (!kanvas) return;
      amati.observe(kanvas);
      const muat = async () => {
        try {
          const { PetaKantor } = await import('./peta-kantor');
          this.peta = new PetaKantor(kanvas, this.tingkat as 'penuh' | 'ringan', () => this.siap3d.set(false));
          saatLebar();
          aturAktif();
          await this.peta.siap;
          this.siap3d.set(true);
        } catch {
          this.siap3d.set(false);
        }
      };
      if ('requestIdleCallback' in window) requestIdleCallback(() => void muat(), { timeout: 1500 });
      else setTimeout(() => void muat(), 300);
    });

    inject(DestroyRef).onDestroy(() => {
      amati.disconnect();
      document.removeEventListener('visibilitychange', aturAktif);
      layarLebar.removeEventListener('change', saatLebar);
      this.peta?.hancurkan();
    });
  }
}
