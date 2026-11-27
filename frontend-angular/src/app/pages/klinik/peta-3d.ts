// Scene 3D hero halaman klinik: denah klinik, perabot, petugas, pasien, dan kamera tur.
// File ini (beserta Three.js) hanya diunduh di perangkat yang memakai mode 3D, lewat import() dinamis.
//
// Model 3D asli (opsional) diletakkan di folder public/3d (lihat docs/MODEL_3D.md):
// - klinik.glb : ruangan dan perabot. Bila ada, perabot kotak bawaan disembunyikan.
// - orang.glb  : satu karakter dengan animasi "jalan" dan "diam". Bila ada, karakter kotak bawaan diganti.
// Bila file belum ada, scene memakai bentuk sederhana dari kode, jadi halaman tetap berfungsi.
import * as THREE from 'three';
import type { GLTF } from 'three/addons/loaders/GLTFLoader.js';
import { DALAM, JALAN_DATANG, LEBAR, LORONG_Z, PINTU_KELUAR, PINTU_MASUK, RUANG, Ruang, WARNA_POLI, depanPintu } from '../../data/alur';

export type Kualitas = 'penuh' | 'ringan';

/** Satu pasien yang harus tampil: di ruangan mana, di posisi mana, dan warnanya. */
export interface Penempatan {
  kunci: string;
  ruang: Ruang;
  slot: { x: number; z: number };
  urutanPoli: number;
  milik: boolean;
  /** Pasien contoh yang mengikuti bar langkah: baju oranye dan diberi label di atas kepala. */
  pemandu: boolean;
}

interface Karakter {
  grup: THREE.Group;
  badan: THREE.Object3D;
  jalur: THREE.Vector3[];
  ruangId: string;
  hilang: boolean;
  fase: number;
  warna: string;
  milik: boolean;
  pemandu: boolean;
  campur?: THREE.AnimationMixer;
  aksi?: { jalan?: THREE.AnimationAction; diam?: THREE.AnimationAction; duduk?: THREE.AnimationAction };
  /** Animasi yang sedang diputar: jalan, diam, atau duduk (saat diam di ruang tunggu). */
  gaya?: 'jalan' | 'diam' | 'duduk';
  /** Pemandu sudah sampai dekat pintu masuk (kamera pembuka tetap dekat sesudahnya). */
  lewatPintu?: boolean;
  /** Kejadian saat titik rute tertentu dicapai: berhenti sebentar di meja petugas, atau memberi kabar ke halaman. */
  acara?: Map<THREE.Vector3, Acara>;
  /** Sedang berhenti (berdiri menghadap petugas) sampai waktu ini. */
  diamSampai?: number;
  /** Pemandu sedang berjalan pulang dari farmasi ke pintu keluar (kamera mengikuti). */
  pulang?: boolean;
  /** Sudah keluar gedung lewat pintu keluar: rutenya tidak diganti lagi, berjalan menjauh lalu hilang. */
  diLuar?: boolean;
  /** Tujuannya kursi pasien (triage, dokter, lab): setelah sampai, duduk menghadap petugas. */
  dudukDiKursi?: boolean;
  /** Rute cerita pemandu (loket, kursi pasien, farmasi/kasir): tidak dirapikan ulang ke titik berdiri standar. */
  ruteKhusus?: boolean;
  /** Arah menghadap saat diam (radian, three.js). Kosong = menghadap meja petugas di sisi dalam ruangan. */
  hadapDiam?: number;
}

/** Kabar ke halaman: pemandu masuk gedung (tur pindah ke Pendaftaran) atau keluar gedung (tur kembali ke awal). */
export type KabarPemandu = 'masuk' | 'keluar';
interface Acara { berhenti?: number; kabar?: KabarPemandu | 'pulang' }

/** Satu daun pintu geser otomatis dari klinik.glb ("<pintu>_kiri" / "<pintu>_kanan"). */
interface DaunPintu {
  daun: THREE.Object3D;
  /** Posisi tertutup. */
  dasar: THREE.Vector3;
  /** Arah geser saat membuka (menjauhi tengah pintu) dikali jarak geser. */
  geser: THREE.Vector3;
  /** Titik tengah pintu (untuk mengukur jarak orang). */
  tengah: THREE.Vector3;
  buka: number;
}
// Pintu mulai membuka saat ada orang sedekat ini (meter), dan seberapa cepat daunnya bergerak.
const JARAK_BUKA_PINTU = 2.2;
const LAJU_PINTU = 5;

/**
 * Kursi pasien tempat pemandu duduk (sama dengan aset-3d/buat_klinik.py): u = dari dinding kiri, v = dari pintu ke
 * dalam, posisi pinggul sedikit di depan sandaran. hadap = arah menghadap saat duduk (radian three.js):
 * PI = ke meja petugas di dinding belakang, -PI/2 = ke barat (analis di samping kursi ambil darah).
 * datang = sisi kursi tempat pemandu masuk: 'samping' (kursi tanpa lengan) atau 'depan' (kursi ambil darah berlengan).
 */
const KURSI_PASIEN: Record<string, { u: number; v: number; hadap: number }> = {
  triage: { u: 1.0, v: 2.47, hadap: Math.PI },       // kursi di depan meja perawat
  dokter: { u: 1.7, v: 2.47, hadap: Math.PI },       // kursi di depan meja dokter
  lab: { u: 5.2, v: 2.05, hadap: -Math.PI / 2 },     // kursi ambil darah, menghadap analis
};

// Lama berhenti (detik) di meja petugas: mendaftar di loket, mengambil obat di farmasi, membayar di kasir.
const BERHENTI = { loket: 2.5, kasir: 2.2, farmasi: 2.5 };

// Meter per detik. Sesuai ayunan kaki animasi "jalan" (±1,5 m per siklus 0,67 detik), jadi kaki tidak tampak meluncur.
// Rute terpanjang antarruangan ±17 m ≈ 7,5 detik; sisa waktu langkah tur dipakai diam di ruangan (lihat tur.ts).
const KECEPATAN = 2.2;
const MAKS_KARAKTER = { penuh: 60, ringan: 24 };
const SKALA_ORANG = 1; // model orang.glb setinggi ~1,7 m, skala asli sama dengan petugas di klinik.glb
const SKALA_BONEKA = 1.5; // boneka bawaan (~1,1 m) diperbesar supaya setinggi orang.glb
const ORANYE = 0x047d78; // tosca Kemenkes (nama tetap ORANYE supaya kode lain tidak berubah)
// Kamera pembuka (langkah "Datang"), koordinat denah. Mula-mula dari jauh (seluruh gedung dan jalan),
// lalu mendekat ke pintu masuk saat pasien contoh sudah dekat pintu.
// Di layar lebar gedung digeser ke kanan supaya tidak tertutup teks; di layar sempit lebih ke tengah.
// Angka-angka ini dicari supaya gedung, trotoar, dan pasien muat di separuh kanan layar 16:9 / 16:10.
const LUAR_JAUH = { pandang: { x: -2, z: 4, y: 3 }, kamera: { x: -25.6, z: 54.5, y: 53.2 }, geserSempit: 16 };
const LUAR_DEKAT = { pandang: { x: -4, z: 8, y: 1.5 }, kamera: { x: -16.1, z: 20.1, y: 7.1 }, geserSempit: 7 };
// Penutup: setelah pemandu keluar lewat pintu keluar, kamera memperlihatkan klinik tampak depan dari seberang jalan,
// dari depan-kanan supaya pintu keluar dan pemandu yang berjalan pulang di sisi timur gedung ikut terlihat.
// Jarak ±42 m dari depan-kanan: fasad, bidang oranye, pintu keluar, dan pasien yang pulang terlihat jelas di separuh
// kanan; sisi kiri gedung (pintu masuk) boleh masuk ke gradasi teks.
const LUAR_DEPAN = { pandang: { x: 19, z: 6, y: 0.5 }, kamera: { x: 43, z: 36.7, y: 16.2 }, geserSempit: -3 };
const JARAK_DEKAT_PINTU = 3.5; // meter: kamera mendekat saat pasien contoh sedekat ini dengan pintu masuk
// Kamera ruangan: jarak dari tengah ruangan (naik, mundur) dan geser ke kanan di layar lebar.
// Cukup jauh supaya seluruh ruangan, papan namanya, dan lorong di depannya terlihat.
const KAMERA_RUANG = { naik: 15.5, mundur: 12, geser: -4 };
// Kamera saat pemandu berjalan pulang: lorong dari pintu kasir & farmasi sampai pintu keluar (koordinat denah).
const KAMERA_PULANG = { x: 30, z: 4.5 };

const ke3d = (p: { x: number; z: number }, y = 0) => new THREE.Vector3(p.x - LEBAR / 2, y, p.z - DALAM / 2);
const atas = (r: Ruang) => r.z < LORONG_Z;
/** Titik di dalam ruangan: u = jarak dari dinding kiri, v = jarak dari sisi pintu (lorong) ke dalam. */
const titik = (r: Ruang, u: number, v: number) => ({ x: r.x + u, z: atas(r) ? r.z + r.d - v : r.z + v });

export class Peta3D {
  private readonly renderer: THREE.WebGLRenderer;
  private readonly scene = new THREE.Scene();
  // Jarak dekat 1 m (kamera terdekat ±19 m dari ruangan): presisi kedalaman cukup untuk lapisan jalan/lantai yang
  // hanya berselisih 1-2 cm walau dilihat dari ±140 m, jadi tidak muncul bintik (z-fighting).
  private readonly kamera = new THREE.PerspectiveCamera(30, 1, 1, 400);
  // Bangunan bawaan dari kode: pelat, lorong, jalur, lantai, dinding, perabot, petugas.
  // Semuanya disembunyikan bila klinik.glb berhasil dimuat.
  private readonly dekor = new THREE.Group();
  private readonly karakter = new Map<string, Karakter>();
  private readonly lantai: THREE.Mesh[] = [];
  // Atap dan fasad depan dari klinik.glb (objek "luar_*"): tampil saat melihat gedung dari luar,
  // memudar saat kamera masuk ke ruangan supaya isi ruangan terlihat.
  private readonly luar: THREE.Mesh[] = [];
  private pudar = 1;
  private readonly pintu: DaunPintu[] = [];
  private readonly papan = new Map<string, { sprite: THREE.Sprite; teks: string }>();
  private readonly jam = new THREE.Clock();
  private readonly raycaster = new THREE.Raycaster();
  private readonly amati: ResizeObserver;
  private aktif = true;
  private frame = 0;
  private waktu = 0;

  // Kamera bergerak halus menuju posisi dan titik pandang tujuan.
  private readonly posKamera = new THREE.Vector3(0, 30, 30);
  private readonly pandang = new THREE.Vector3();
  private readonly posTujuan = new THREE.Vector3(0, 17, 17.5);
  private readonly pandangTujuan = new THREE.Vector3();
  private fokusRuang: string | null = null;
  private geserTeks = true;

  /** Selesai saat model .glb sudah dimuat (atau gagal dimuat): halaman baru menampilkan scene sesudahnya. */
  readonly siap: Promise<void>;
  // Panggilan fokus() pertama langsung menempatkan kamera (tanpa meluncur dari posisi awal sembarang).
  private kameraDitempatkan = false;

  private modelOrang: GLTF | null = null;
  private salinKerangka: ((o: THREE.Object3D) => THREE.Object3D) | null = null;

  constructor(
    private readonly canvas: HTMLCanvasElement,
    private readonly kualitas: Kualitas,
    private readonly saatPilih: (ruangId: string) => void,
    private readonly saatGagal: () => void,
    private readonly saatKabar: (kabar: KabarPemandu) => void = () => {},
  ) {
    const penuh = kualitas === 'penuh';
    this.renderer = new THREE.WebGLRenderer({ canvas, antialias: penuh, alpha: true, powerPreference: penuh ? 'high-performance' : 'low-power' });
    this.renderer.setPixelRatio(Math.min(window.devicePixelRatio, penuh ? 2 : 1.25));
    this.renderer.shadowMap.enabled = penuh;
    this.renderer.shadowMap.type = THREE.PCFSoftShadowMap;
    this.renderer.outputColorSpace = THREE.SRGBColorSpace;

    canvas.addEventListener('webglcontextlost', this.kontekHilang);
    canvas.addEventListener('click', this.klik);

    this.bangunGedung();
    this.scene.add(this.dekor);
    this.kamera.position.copy(this.posKamera);
    this.amati = new ResizeObserver(() => this.ukurUlang());
    this.amati.observe(canvas);
    this.ukurUlang();
    this.putar();
    this.siap = this.muatModel();
  }

  // ------------------------------------------------------------------ dipanggil dari komponen

  setAktif(aktif: boolean) {
    if (aktif === this.aktif) return;
    this.aktif = aktif;
    if (aktif) { this.jam.getDelta(); this.putar(); }
    else cancelAnimationFrame(this.frame);
  }

  /**
   * Arahkan kamera ke satu ruangan, atau ke seluruh denah (null).
   * geserTeks: di layar lebar, isi scene digeser ke kanan supaya tidak tertutup teks di kiri.
   */
  fokus(ruangId: string | null, geserTeks: boolean) {
    this.fokusRuang = ruangId;
    this.geserTeks = geserTeks;
    const r = RUANG.find((x) => x.id === ruangId);
    if (!r) {
      this.kameraLuar();
    } else {
      const tengah = ke3d({ x: r.x + r.w / 2, z: r.z + r.d / 2 });
      this.pandangTujuan.copy(tengah);
      // Ruangan dilihat dari depan (lorong, selatan), cukup jauh supaya papan nama ruangan ikut terlihat.
      this.posTujuan.copy(tengah).add(new THREE.Vector3(0, KAMERA_RUANG.naik, atas(r) ? KAMERA_RUANG.mundur : -KAMERA_RUANG.mundur));
    }
    if (geserTeks && r) {
      const maju = this.pandangTujuan.clone().sub(this.posTujuan).normalize();
      const kanan = maju.cross(new THREE.Vector3(0, 1, 0)).normalize();
      const geser = kanan.multiplyScalar(KAMERA_RUANG.geser);
      this.posTujuan.add(geser);
      this.pandangTujuan.add(geser);
    }
    if (!this.kameraDitempatkan) {
      this.kameraDitempatkan = true;
      this.posKamera.copy(this.posTujuan);
      this.pandang.copy(this.pandangTujuan);
    }
    for (const m of this.lantai) {
      const bahan = m.material as THREE.MeshStandardMaterial;
      bahan.emissive?.setHex(m.userData['ruangId'] === ruangId ? 0x2a1606 : 0x000000);
    }
    // Hanya papan ruangan yang dituju yang tampil. Saat melihat gedung dari luar, semua papan disembunyikan.
    for (const [id, p] of this.papan) p.sprite.visible = id === ruangId;
  }

  /**
   * Kamera langkah Datang: jauh dulu, mendekat ke pintu masuk saat pasien contoh sudah dekat pintu.
   * Sebelum pasien contoh berikutnya datang, selama pemandu sebelumnya berjalan pulang di luar gedung,
   * kamera memperlihatkan klinik tampak depan.
   */
  private kameraLuar() {
    const pemandu = [...this.karakter.values()].find((k) => k.pemandu && !k.hilang);
    const pulang = [...this.karakter.values()].some((k) => k.pemandu && k.hilang && k.diLuar);
    if (pemandu && pemandu.grup.position.distanceTo(ke3d(PINTU_MASUK)) < JARAK_DEKAT_PINTU) pemandu.lewatPintu = true;
    const dekat = !!pemandu?.lewatPintu;
    const { pandang, kamera, geserSempit } = !pemandu && pulang ? LUAR_DEPAN : dekat ? LUAR_DEKAT : LUAR_JAUH;
    const geser = this.geserTeks ? 0 : geserSempit;
    this.pandangTujuan.copy(ke3d({ x: pandang.x + geser, z: pandang.z }, pandang.y));
    this.posTujuan.copy(ke3d({ x: kamera.x + geser, z: kamera.z }, kamera.y));
    // Sudut-sudut ini disusun untuk layar 16:9. Di layar yang lebih sempit (16:10, 4:3) kamera mundur sebanding,
    // jadi posisi horizontal gedung di layar tetap sama (tetap di sebelah kanan teks) dan tidak terpotong.
    const mundur = this.geserTeks ? Math.max(1, 16 / 9 / this.kamera.aspect) : 1;
    if (mundur > 1) this.posTujuan.sub(this.pandangTujuan).multiplyScalar(mundur).add(this.pandangTujuan);
  }

  /** Samakan karakter pasien dengan daftar terbaru. */
  perbarui(daftar: Penempatan[]) {
    const maks = MAKS_KARAKTER[this.kualitas];
    const tampil = daftar.filter((p, i) => p.milik || i < maks);
    const ada = new Set(tampil.map((p) => p.kunci));

    for (const p of tampil) {
      const tujuan = ke3d(p.slot);
      let k = this.karakter.get(p.kunci);
      const warna = p.milik ? '#03635f' : p.pemandu ? '#047d78' : WARNA_POLI[p.urutanPoli % WARNA_POLI.length];
      if (!k) {
        k = this.buatKarakter(warna, p.milik, p.pemandu);
        // Muncul di trotoar kiri gedung, berjalan ke pintu masuk tanpa berhenti, masuk ke lorong, lalu ke ruangannya.
        k.grup.position.copy(ke3d(JALAN_DATANG[0]));
        this.scene.add(k.grup);
        this.karakter.set(p.kunci, k);
        const pintu = ke3d(PINTU_MASUK);
        k.jalur = [...JALAN_DATANG.slice(1).map((t) => ke3d(t)), pintu, ke3d({ x: PINTU_MASUK.x, z: LORONG_Z }),
          ...this.masukRuang(p.ruang, p.slot, k)];
        if (k.pemandu) this.tandai(k, pintu, { kabar: 'masuk' });
      } else if (k.ruangId !== p.ruang.id) {
        // Pindah ruangan: dari posisi sekarang ke lorong, menyusuri lorong, lalu masuk lewat pintu ruangan tujuan.
        k.pulang = false;
        k.diamSampai = undefined;
        const lorong = this.keLorong(k);
        k.dudukDiKursi = false;
        k.hadapDiam = undefined;
        k.jalur = [...lorong, ...this.masukRuang(p.ruang, p.slot, k)];
      } else if (!k.jalur.length && !k.ruteKhusus && k.grup.position.distanceTo(tujuan) > 0.05) {
        k.jalur = [tujuan];
      }
      k.ruangId = p.ruang.id;
      if (k.milik !== p.milik || k.warna !== warna) this.ubahTampilan(k, warna, p.milik);
    }

    for (const [kunci, k] of this.karakter) {
      if (ada.has(kunci) || k.hilang) continue;
      k.hilang = true;
      if (k.diLuar) continue; // sudah di luar gedung: lanjut berjalan menjauh
      k.diamSampai = undefined;
      k.jalur = [...this.keLorong(k), ke3d({ x: PINTU_KELUAR.x, z: LORONG_Z }), ke3d(PINTU_KELUAR)];
    }
  }

  // Jarak "di depan" kursi (ke arah loket), tempat berjalan menyamping di antara baris kursi ruang tunggu.
  // Ruangan lain tidak berkursi, jadi pasien langsung menyamping di garis tempatnya berdiri.
  private static depan(r: Ruang) {
    return r.id === 'tunggu' ? (atas(r) ? -0.5 : 0.5) : 0;
  }

  private tandai(k: Karakter, titikRute: THREE.Vector3, acara: Acara) {
    (k.acara ??= new Map()).set(titikRute, acara);
  }

  /**
   * Masuk lurus lewat pintu ruangan, menyamping di depan barisnya, lalu ke posisinya (tidak menembus kursi).
   * Pemandu punya rute cerita sendiri di dua ruangan:
   * - Pendaftaran: berhenti dulu di loket (mendaftar), baru duduk di kursinya.
   * - Farmasi & kasir: ambil obat di farmasi, bayar di kasir, lalu pulang lewat pintu keluar dan menjauh dari gedung.
   */
  private masukRuang(r: Ruang, slot: { x: number; z: number }, k?: Karakter) {
    const pintu = depanPintu(r);
    if (k) k.ruteKhusus = !!k.pemandu && (r.id === 'tunggu' || r.id === 'kasir' || !!KURSI_PASIEN[r.id]);
    if (k?.pemandu && r.id === 'tunggu') {
      const loket = ke3d(titik(r, 3.2, 2.35));
      const depan = slot.z + Peta3D.depan(r);
      this.tandai(k, loket, { berhenti: BERHENTI.loket });
      return [ke3d(pintu), ke3d({ x: pintu.x, z: loket.z + DALAM / 2 }), loket, ke3d({ x: slot.x, z: depan }), ke3d(slot)];
    }
    const kursi = KURSI_PASIEN[r.id];
    if (k?.pemandu && kursi) {
      // Triage, dokter, lab: masuk lurus lewat pintu sampai sejajar kursi, menyamping ke kursi, lalu duduk.
      // (Kursi ambil darah menghadap ke barat, jadi dari arah pintu pemandu datang tepat dari depannya.)
      const duduk = titik(r, kursi.u, kursi.v);
      k.dudukDiKursi = true;
      k.hadapDiam = kursi.hadap;
      return [ke3d(pintu), ke3d({ x: pintu.x, z: duduk.z }), ke3d(duduk)];
    }
    if (k?.pemandu && r.id === 'kasir') {
      const kasir = ke3d(titik(r, 4.95, 2.0));
      const farmasi = ke3d(titik(r, 1.85, 2.0));
      const tengah = ke3d({ x: pintu.x, z: kasir.z + DALAM / 2 });
      const keluarRuangan = tengah.clone();
      const pintuKeluar = ke3d(PINTU_KELUAR);
      this.tandai(k, farmasi, { berhenti: BERHENTI.farmasi });
      this.tandai(k, kasir, { berhenti: BERHENTI.kasir });
      this.tandai(k, keluarRuangan, { kabar: 'pulang' });
      this.tandai(k, pintuKeluar, { kabar: 'keluar' });
      return [ke3d(pintu), tengah, farmasi, kasir, keluarRuangan, ke3d(pintu), pintuKeluar,
        ke3d({ x: LEBAR + 3.5, z: LORONG_Z }), ke3d({ x: LEBAR + 3.5, z: JALAN_DATANG[0].z }), ke3d({ x: LEBAR + 7, z: JALAN_DATANG[0].z })];
    }
    const depan = slot.z + Peta3D.depan(r);
    const jalur = [ke3d(pintu), ke3d({ x: pintu.x, z: depan }), ke3d({ x: slot.x, z: depan }), ke3d(slot)];
    return jalur.filter((v, i) => i === 0 || v.distanceTo(jalur[i - 1]) > 0.01); // buang titik kembar
  }

  /**
   * Rute dari posisi sekarang sampai garis lorong, selalu lewat pintu ruangan (tidak menembus dinding/kursi,
   * tidak berbalik arah). Bila sedang berjalan dan rutenya masih melewati lorong, rute itu dilanjutkan saja.
   */
  private keLorong(k: Karakter) {
    const zLorong = LORONG_Z - DALAM / 2;
    const i = k.jalur.findIndex((v) => Math.abs(v.z - zLorong) < 0.01);
    if (i >= 0) return k.jalur.slice(0, i + 1);
    return this.keluarRuang(k);
  }

  /** Kebalikan masukRuang: maju ke depan barisnya, menyamping ke tengah ruangan, lalu keluar lewat pintu. */
  private keluarRuang(k: Karakter) {
    const r = RUANG.find((x) => x.id === k.ruangId);
    if (!r) return [];
    const p = k.grup.position;
    const pintu = ke3d(depanPintu(r));
    if (Math.abs(p.x - pintu.x) < 0.05) return [pintu]; // sudah di jalur tengah ruangan
    // Sedang duduk/berdiri di tempatnya: maju dulu ke depan baris. Sedang berjalan menyamping: tetap di barisnya.
    const depan = k.jalur.length ? p.z : p.z + Peta3D.depan(r);
    return [new THREE.Vector3(p.x, 0, depan), new THREE.Vector3(pintu.x, 0, depan), pintu];
  }

  hancurkan() {
    cancelAnimationFrame(this.frame);
    this.amati.disconnect();
    this.canvas.removeEventListener('webglcontextlost', this.kontekHilang);
    this.canvas.removeEventListener('click', this.klik);
    this.scene.traverse((o) => {
      const m = o as THREE.Mesh;
      m.geometry?.dispose();
      const bahan = m.material as THREE.Material | THREE.Material[] | undefined;
      for (const b of Array.isArray(bahan) ? bahan : bahan ? [bahan] : []) {
        (b as THREE.MeshStandardMaterial).map?.dispose();
        b.dispose();
      }
    });
    this.renderer.dispose();
  }

  // ------------------------------------------------------------------ gedung dan perabot

  private bahan(warna: THREE.ColorRepresentation, kasar = 0.85) {
    return new THREE.MeshStandardMaterial({ color: warna, roughness: kasar, metalness: 0 });
  }

  private kotak(w: number, h: number, d: number, warna: THREE.ColorRepresentation, pos: THREE.Vector3, induk: THREE.Object3D = this.dekor) {
    const m = new THREE.Mesh(new THREE.BoxGeometry(w, h, d), this.bahan(warna));
    m.position.copy(pos);
    m.castShadow = m.receiveShadow = this.kualitas === 'penuh';
    induk.add(m);
    return m;
  }

  private bangunGedung() {
    const penuh = this.kualitas === 'penuh';
    this.scene.fog = new THREE.Fog(0xf1f7f6, 140, 280); // kamera terjauh (tampak depan, layar 4:3) berjarak ±135 m

    this.scene.add(new THREE.HemisphereLight(0xfff8f0, 0xe7d8c6, penuh ? 1.5 : 2.1));
    const matahari = new THREE.DirectionalLight(0xfff3e6, penuh ? 2.2 : 1.4);
    matahari.position.set(-18, 32, 22);
    if (penuh) {
      // Bayangan mencakup gedung 32 m, menara, dan trotoar di depan.
      matahari.castShadow = true;
      matahari.shadow.mapSize.set(4096, 4096);
      matahari.shadow.bias = -0.0005;
      matahari.shadow.normalBias = 0.03; // cegah pola bayangan (shadow acne) di area bayangan yang luas
      Object.assign(matahari.shadow.camera, { left: -24, right: 24, top: 20, bottom: -20, far: 100 });
    }
    this.scene.add(matahari);

    // Halaman luar dengan garis kotak tipis, lalu pelat lantai gedung.
    const halaman = new THREE.Mesh(new THREE.PlaneGeometry(140, 140), this.bahan(0xf1f7f6, 1));
    halaman.rotation.x = -Math.PI / 2;
    halaman.position.y = -0.32;
    halaman.receiveShadow = penuh;
    this.scene.add(halaman);
    const kisi = new THREE.GridHelper(140, 70, 0xd5e6e4, 0xe2eeec);
    kisi.position.y = -0.31;
    this.scene.add(kisi);
    this.kotak(LEBAR + 2.4, 0.3, DALAM + 2.4, 0xffffff, new THREE.Vector3(0, -0.15, 0));
    this.kotak(LEBAR + 2.4, 0.02, 4, 0xe6f0ef, new THREE.Vector3(0, 0.01, LORONG_Z - DALAM / 2));

    this.jalurOranye();

    for (const r of RUANG) {
      const lantai = new THREE.Mesh(new THREE.BoxGeometry(r.w - 0.15, 0.06, r.d - 0.15), this.bahan(r.warna, 0.95));
      lantai.position.copy(ke3d({ x: r.x + r.w / 2, z: r.z + r.d / 2 }, 0.03));
      lantai.receiveShadow = penuh;
      lantai.userData['ruangId'] = r.id;
      this.lantai.push(lantai);
      this.dekor.add(lantai);
      this.dinding(r);
      this.perabot(r);
      this.tulisPapan(r);
    }
  }

  /** Garis oranye di lantai: dari pintu masuk menyusuri lorong, bercabang ke setiap pintu ruangan. */
  private jalurOranye() {
    const bahan = new THREE.MeshBasicMaterial({ color: ORANYE, transparent: true, opacity: 0.75 });
    const garis = (a: { x: number; z: number }, b: { x: number; z: number }) => {
      const panjang = Math.hypot(b.x - a.x, b.z - a.z);
      const g = new THREE.Mesh(new THREE.BoxGeometry(panjang + 0.12, 0.015, 0.12), bahan);
      g.position.copy(ke3d({ x: (a.x + b.x) / 2, z: (a.z + b.z) / 2 }, 0.035));
      g.rotation.y = -Math.atan2(b.z - a.z, b.x - a.x);
      this.dekor.add(g);
    };
    garis({ x: PINTU_MASUK.x, z: DALAM }, { x: PINTU_MASUK.x, z: LORONG_Z }); // mulai dari pintu, tidak di luar gedung
    garis({ x: PINTU_MASUK.x, z: LORONG_Z }, PINTU_KELUAR);
    for (const r of RUANG) garis(depanPintu(r), titik(r, r.w / 2, 1.1));
  }

  private dinding(r: Ruang) {
    const tinggi = 1.15;
    const putih = this.bahan(0xffffff, 0.9);
    const lis = new THREE.MeshBasicMaterial({ color: ORANYE });
    const tembok = (a: { x: number; z: number }, b: { x: number; z: number }, t: number, beriLis: boolean) => {
      const panjang = Math.hypot(b.x - a.x, b.z - a.z);
      if (panjang < 0.05) return;
      const sudut = -Math.atan2(b.z - a.z, b.x - a.x);
      const m = new THREE.Mesh(new THREE.BoxGeometry(panjang + 0.14, t, 0.14), putih);
      m.position.copy(ke3d({ x: (a.x + b.x) / 2, z: (a.z + b.z) / 2 }, t / 2));
      m.rotation.y = sudut;
      m.castShadow = m.receiveShadow = this.kualitas === 'penuh';
      this.dekor.add(m);
      if (!beriLis) return;
      const garis = new THREE.Mesh(new THREE.BoxGeometry(panjang + 0.16, 0.06, 0.16), lis);
      garis.position.copy(m.position).setY(t + 0.03);
      garis.rotation.y = sudut;
      this.dekor.add(garis);
    };
    const jauh = atas(r) ? r.z : r.z + r.d;
    const dekat = atas(r) ? r.z + r.d : r.z;
    tembok({ x: r.x, z: jauh }, { x: r.x + r.w, z: jauh }, tinggi, true);
    tembok({ x: r.x, z: r.z }, { x: r.x, z: r.z + r.d }, tinggi, true);
    tembok({ x: r.x + r.w, z: r.z }, { x: r.x + r.w, z: r.z + r.d }, tinggi, true);
    // Dinding sisi lorong lebih rendah supaya isi ruangan terlihat dari kamera.
    const pintu = 1.5;
    tembok({ x: r.x, z: dekat }, { x: r.x + r.w / 2 - pintu / 2, z: dekat }, 0.35, false);
    tembok({ x: r.x + r.w / 2 + pintu / 2, z: dekat }, { x: r.x + r.w, z: dekat }, 0.35, false);
  }

  /** Perabot sederhana per ruangan. Petugas ditaruh di balik meja menghadap pasien. */
  private perabot(r: Ruang) {
    const v = (u: number, w: number, y: number) => ke3d(titik(r, u, w), y);
    const kayu = 0xe9d8c2, putih = 0xffffff, mint = 0xbfe3d5, gelap = 0x2b2b2b, oranye = ORANYE;
    const hadap = atas(r) ? 0 : Math.PI; // petugas menghadap ke arah lorong

    switch (r.id) {
      case 'tunggu': {
        this.kotak(3.6, 0.85, 0.6, putih, v(2.2, 3.05, 0.42));
        this.kotak(3.6, 0.05, 0.66, kayu, v(2.2, 3.05, 0.87));
        this.kotak(3.62, 0.18, 0.04, oranye, v(2.2, 2.73, 0.6));
        for (const u of [1.3, 3.1]) {
          this.kotak(0.45, 0.3, 0.05, gelap, v(u, 3.1, 1.05));
          this.petugas(v(u, 3.6, 0), hadap, 0x2f5d8a);
        }
        // Kursi tunggu oranye di sisi kanan
        for (const w of [0.9, 1.8]) for (const du of [0, 0.55]) {
          this.kotak(0.45, 0.08, 0.45, oranye, v(5.0 + du, w, 0.42));
          this.kotak(0.45, 0.42, 0.08, oranye, v(5.0 + du, w + 0.22, 0.62));
        }
        this.tanaman(v(0.5, 3.5, 0));
        break;
      }
      case 'triage': {
        this.kotak(1.9, 0.45, 0.8, putih, v(1.3, 3.2, 0.28));
        this.kotak(1.9, 0.1, 0.8, mint, v(1.3, 3.2, 0.55));
        this.kotak(0.4, 0.06, 0.4, putih, v(3.3, 2.6, 0.06)); // timbangan
        this.kotak(0.06, 1.3, 0.06, 0x9aa3a8, v(3.3, 2.78, 0.68));
        this.petugas(v(2.6, 3.0, 0), hadap, 0x4fb39a);
        break;
      }
      case 'dokter': {
        for (const u of [1.1, 3.0, 4.9]) {
          this.kotak(1.2, 0.72, 0.6, kayu, v(u, 3.1, 0.36));
          this.kotak(0.4, 0.3, 0.05, gelap, v(u, 3.15, 0.9));
          this.petugas(v(u, 3.6, 0), hadap, 0xf4f4f4);
          if (u < 4) this.kotak(0.06, 1.0, 1.0, mint, v(u + 0.95, 3.0, 0.5)); // sekat
        }
        break;
      }
      case 'lab': {
        this.kotak(4.4, 0.85, 0.6, putih, v(2.6, 3.1, 0.42));
        this.kotak(4.4, 0.05, 0.66, 0xdfe7ee, v(2.6, 3.1, 0.87));
        for (const u of [1.0, 1.8, 3.4]) this.kotak(0.3, 0.35, 0.3, 0xcfd8e3, v(u, 3.15, 1.07));
        this.kotak(0.8, 1.6, 0.7, 0xeef2f6, v(5.3, 3.35, 0.8)); // kulkas sampel
        this.petugas(v(2.4, 3.65, 0), hadap, 0xf4f4f4);
        break;
      }
      case 'kasir': {
        // Rak obat warna-warni di dinding belakang
        this.kotak(2.4, 1.5, 0.35, putih, v(1.4, 3.65, 0.75));
        const warna = [0xf2a65a, 0x6aa9d8, 0xe0607e, 0x7cc49b, 0xf2d06b];
        for (let i = 0; i < 12; i++) {
          this.kotak(0.32, 0.22, 0.2, warna[i % warna.length], v(0.5 + (i % 6) * 0.36, 3.55, 0.45 + Math.floor(i / 6) * 0.45));
        }
        this.kotak(1.8, 0.85, 0.55, putih, v(1.3, 2.75, 0.42));
        this.kotak(1.2, 0.85, 0.55, putih, v(3.25, 2.75, 0.42));
        this.kotak(1.2, 0.16, 0.04, oranye, v(3.25, 2.46, 0.6));
        this.petugas(v(1.3, 3.15, 0), hadap, 0xf4f4f4);
        this.petugas(v(3.25, 3.15, 0), hadap, 0x2f5d8a);
        break;
      }
      case 'keluar': {
        this.kotak(1.6, 2.0, 0.16, 0xdcd3c7, v(3, 3.9, 1.0)); // pintu keluar
        this.kotak(1.1, 1.7, 0.18, mint, v(3, 3.85, 0.85));
        this.tanaman(v(0.6, 3.4, 0));
        this.tanaman(v(5.4, 3.4, 0));
        break;
      }
    }
  }

  private tanaman(pos: THREE.Vector3) {
    this.kotak(0.4, 0.4, 0.4, 0xe8dccd, pos.clone().setY(0.2));
    const daun = new THREE.Mesh(new THREE.IcosahedronGeometry(0.45, 0), this.bahan(0x5fa36b));
    daun.position.copy(pos).setY(0.78);
    daun.castShadow = this.kualitas === 'penuh';
    this.dekor.add(daun);
  }

  private petugas(pos: THREE.Vector3, hadap: number, baju: number) {
    const o = this.bonekaKotak(new THREE.Color(baju).getStyle());
    o.position.copy(pos);
    o.rotation.y = hadap;
    this.dekor.add(o);
  }

  /** Papan nama oranye melayang di atas ruangan, berisi nomor langkah dan nama ruangan. */
  private tulisPapan(r: Ruang) {
    const teks = `${r.nomor ? `${r.nomor}  ` : ''}${r.singkat.toUpperCase()}`;
    const lama = this.papan.get(r.id);
    if (lama?.teks === teks) return;

    const c = document.createElement('canvas');
    const g = c.getContext('2d')!;
    const font = '700 38px "Plus Jakarta Sans Variable", system-ui, sans-serif';
    g.font = font;
    c.width = Math.ceil(g.measureText(teks).width) + 64;
    c.height = 72;
    g.font = font;
    g.fillStyle = '#047d78';
    g.beginPath();
    g.roundRect(0, 0, c.width, c.height, 14);
    g.fill();
    g.fillStyle = '#ffffff';
    g.textBaseline = 'middle';
    g.fillText(teks, 32, c.height / 2 + 2);

    const tekstur = new THREE.CanvasTexture(c);
    tekstur.colorSpace = THREE.SRGBColorSpace;
    const sprite = lama?.sprite ?? new THREE.Sprite(new THREE.SpriteMaterial({ depthTest: false, transparent: true }));
    const bahan = sprite.material as THREE.SpriteMaterial;
    bahan.map?.dispose();
    bahan.map = tekstur;
    bahan.needsUpdate = true;
    const tinggi = 0.5;
    sprite.scale.set((tinggi * c.width) / c.height, tinggi, 1);
    sprite.position.copy(ke3d(titik(r, r.w / 2, r.d - 0.3), 3.0)); // di atas dinding 2,6 m
    sprite.renderOrder = 10;
    if (!lama) this.scene.add(sprite);
    sprite.visible = this.fokusRuang === r.id;
    this.papan.set(r.id, { sprite, teks });
  }

  // ------------------------------------------------------------------ karakter

  /** Orang sederhana dari bentuk dasar: kaki, badan kapsul, kepala, rambut. Menghadap +z. */
  private bonekaKotak(warnaBaju: string): THREE.Group {
    const segi = this.kualitas === 'penuh' ? 12 : 7;
    const g = new THREE.Group();
    const celana = this.bahan(0x30384a);
    for (const x of [-0.07, 0.07]) {
      const kaki = new THREE.Mesh(new THREE.CapsuleGeometry(0.055, 0.32, 3, segi), celana);
      kaki.position.set(x, 0.22, 0);
      kaki.name = x < 0 ? 'kakiKiri' : 'kakiKanan';
      g.add(kaki);
    }
    const badan = new THREE.Mesh(new THREE.CapsuleGeometry(0.15, 0.3, 4, segi), this.bahan(warnaBaju));
    badan.position.y = 0.64;
    badan.name = 'baju';
    const kepala = new THREE.Mesh(new THREE.SphereGeometry(0.13, segi, segi), this.bahan(0xe9c2a0));
    kepala.position.y = 1.0;
    const rambut = new THREE.Mesh(new THREE.SphereGeometry(0.135, segi, segi, 0, Math.PI * 2, 0, Math.PI / 2), this.bahan(0x2a211c));
    rambut.position.y = 1.02;
    rambut.rotation.x = -0.25;
    g.add(badan, kepala, rambut);
    g.scale.setScalar(SKALA_BONEKA);
    g.traverse((o) => { o.castShadow = this.kualitas === 'penuh'; });
    return g;
  }

  private buatKarakter(warna: string, milik: boolean, pemandu: boolean): Karakter {
    const k: Karakter = { grup: new THREE.Group(), badan: new THREE.Group(), jalur: [], ruangId: '', hilang: false, fase: Math.random() * 6, warna, milik, pemandu };
    if (pemandu) k.grup.add(this.labelKecil('Pasien contoh'));
    this.pasangBadan(k);
    return k;
  }

  /** Isi grup karakter dengan model orang.glb bila sudah dimuat, atau boneka sederhana. */
  private pasangBadan(k: Karakter) {
    k.grup.remove(k.badan);
    k.campur?.stopAllAction();
    k.campur = undefined;
    k.aksi = undefined;
    k.gaya = undefined;
    if (this.modelOrang && this.salinKerangka) {
      const badan = this.salinKerangka(this.modelOrang.scene);
      badan.scale.setScalar(SKALA_ORANG);
      badan.traverse((o) => {
        const m = o as THREE.Mesh;
        if (!m.isMesh) return;
        m.castShadow = this.kualitas === 'penuh';
        const bahan = m.material as THREE.MeshStandardMaterial;
        if (/baju|shirt|kaos/i.test(bahan.name) || /baju|shirt|kaos/i.test(m.name)) {
          m.material = bahan.clone();
          m.name = 'baju';
        }
      });
      k.campur = new THREE.AnimationMixer(badan);
      const klip = (pola: RegExp) => this.modelOrang!.animations.find((a) => pola.test(a.name));
      const jalan = klip(/jalan|walk/i);
      const diam = klip(/diam|idle/i);
      const duduk = klip(/duduk|sit/i);
      k.aksi = { jalan: jalan && k.campur.clipAction(jalan), diam: diam && k.campur.clipAction(diam), duduk: duduk && k.campur.clipAction(duduk) };
      k.badan = badan;
    } else {
      k.badan = this.bonekaKotak(k.warna);
    }
    k.grup.add(k.badan);
    this.ubahTampilan(k, k.warna, k.milik);
  }

  private ubahTampilan(k: Karakter, warna: string, milik: boolean) {
    k.warna = warna;
    k.milik = milik;
    k.badan.traverse((o) => {
      const m = o as THREE.Mesh;
      if (m.isMesh && m.name === 'baju') (m.material as THREE.MeshStandardMaterial).color.set(warna);
    });
    // Karakter milik pengunjung: lebih besar dan diberi lingkaran oranye di lantai.
    const lama = k.grup.getObjectByName('cincin');
    if (lama) k.grup.remove(lama);
    k.grup.scale.setScalar(milik ? 1.12 : 1);
    if (!milik) return;
    const c = new THREE.Mesh(new THREE.RingGeometry(0.28, 0.38, 28), new THREE.MeshBasicMaterial({ color: 0x03635f, side: THREE.DoubleSide }));
    c.name = 'cincin';
    c.rotation.x = -Math.PI / 2;
    c.position.y = 0.07;
    k.grup.add(c);
  }

  /** Label kecil putih yang melayang di atas kepala karakter. */
  private labelKecil(teks: string): THREE.Sprite {
    const c = document.createElement('canvas');
    const g = c.getContext('2d')!;
    const font = '700 30px "Plus Jakarta Sans Variable", system-ui, sans-serif';
    g.font = font;
    c.width = Math.ceil(g.measureText(teks).width) + 36;
    c.height = 50;
    g.font = font;
    g.fillStyle = '#ffffff';
    g.beginPath();
    g.roundRect(0, 0, c.width, c.height, 25);
    g.fill();
    g.fillStyle = '#03635f';
    g.textBaseline = 'middle';
    g.fillText(teks, 18, c.height / 2 + 1);
    const tekstur = new THREE.CanvasTexture(c);
    tekstur.colorSpace = THREE.SRGBColorSpace;
    // depthTest aktif: label ikut tertutup dinding/atap seperti orangnya, tidak tampil menembus dinding.
    const s = new THREE.Sprite(new THREE.SpriteMaterial({ map: tekstur, depthTest: true, depthWrite: false, transparent: true }));
    const tinggi = 0.26;
    s.scale.set((tinggi * c.width) / c.height, tinggi, 1);
    s.position.y = 2.05;
    s.renderOrder = 11;
    return s;
  }

  // ------------------------------------------------------------------ model .glb opsional

  private async muatModel() {
    const ada = async (url: string) => {
      try {
        const r = await fetch(url, { method: 'HEAD' });
        return r.ok && !(r.headers.get('content-type') ?? '').includes('text/html');
      } catch { return false; }
    };
    const [adaKlinik, adaOrang] = await Promise.all([ada('/3d/klinik.glb'), ada('/3d/orang.glb')]);
    if (!adaKlinik && !adaOrang) return;

    const [{ GLTFLoader }, { MeshoptDecoder }, { clone }] = await Promise.all([
      import('three/addons/loaders/GLTFLoader.js'),
      import('three/addons/libs/meshopt_decoder.module.js'),
      import('three/addons/utils/SkeletonUtils.js'),
    ]);
    const loader = new GLTFLoader().setMeshoptDecoder(MeshoptDecoder);

    if (adaKlinik) {
      try {
        const gltf = await loader.loadAsync('/3d/klinik.glb');
        const lantaiModel: THREE.Mesh[] = [];
        gltf.scene.traverse((o) => {
          const m = o as THREE.Mesh;
          if (!m.isMesh) return;
          m.castShadow = m.receiveShadow = this.kualitas === 'penuh';
          if (/^luar_/.test(o.name) || /^luar_/.test(o.parent?.name ?? '')) {
            // Bahan dipakai bersama objek lain, jadi disalin supaya hanya bagian luar yang memudar.
            const b = (m.material as THREE.MeshStandardMaterial).clone();
            b.userData['alpha'] = b.opacity;
            b.transparent = true;
            m.material = b;
            this.luar.push(m);
          }
          const id = /^ruang_(\w+)/.exec(o.name)?.[1];
          if (id) { m.userData['ruangId'] = id; lantaiModel.push(m); }
        });
        this.scene.add(gltf.scene);
        this.dekor.visible = false;
        this.siapkanPintu(gltf.scene);
        // Lantai model (ruang_*) dipakai untuk klik dan sorot. Bila tidak ada, lantai bawaan tetap tampil.
        if (lantaiModel.length) this.lantai.splice(0, this.lantai.length, ...lantaiModel);
        else for (const m of this.lantai) this.scene.attach(m);
        this.fokus(this.fokusRuang, this.geserTeks);
      } catch (e) {
        console.warn('klinik.glb gagal dimuat, memakai perabot bawaan.', e);
      }
    }
    if (adaOrang) {
      try {
        this.modelOrang = await loader.loadAsync('/3d/orang.glb');
        this.salinKerangka = clone;
        for (const k of this.karakter.values()) this.pasangBadan(k);
      } catch (e) {
        console.warn('orang.glb gagal dimuat, memakai karakter bawaan.', e);
      }
    }
  }

  // ------------------------------------------------------------------ animasi dan interaksi

  private readonly putar = () => {
    if (!this.aktif) return;
    this.frame = requestAnimationFrame(this.putar);
    const dt = Math.min(this.jam.getDelta(), 0.1);
    this.waktu += dt;

    // Kamera meluncur halus ke tujuan, ditambah goyangan kecil supaya terasa hidup.
    if (!this.fokusRuang) this.kameraLuar();
    else if (this.fokusRuang === 'kasir') this.kameraPulang();
    const a = 1 - Math.exp(-dt * (this.fokusRuang ? 2.2 : 1.2)); // di luar lebih pelan, terasa seperti mendekat
    this.posKamera.lerp(this.posTujuan, a);
    this.pandang.lerp(this.pandangTujuan, a);
    const goyang = this.fokusRuang ? 0.25 : 0.6;
    this.kamera.position.set(this.posKamera.x + Math.sin(this.waktu * 0.25) * goyang, this.posKamera.y, this.posKamera.z);
    this.kamera.lookAt(this.pandang);

    // Atap dan fasad memudar saat kamera masuk ke ruangan, muncul lagi saat kembali ke luar.
    const pudar = this.fokusRuang ? 0 : 1;
    if (Math.abs(this.pudar - pudar) > 0.001) {
      this.pudar += (pudar - this.pudar) * (1 - Math.exp(-dt * 3));
      for (const m of this.luar) {
        const b = m.material as THREE.MeshStandardMaterial;
        b.opacity = this.pudar * (b.userData['alpha'] ?? 1);
        b.depthWrite = this.pudar > 0.97;
        m.visible = this.pudar > 0.02;
      }
    }

    for (const [kunci, k] of this.karakter) {
      const berhenti = k.diamSampai !== undefined && this.waktu < k.diamSampai;
      const jalan = k.jalur.length > 0 && !berhenti;
      if (berhenti) {
        // Berdiri menghadap petugas (meja ada di sisi dalam ruangan).
        const r = RUANG.find((x) => x.id === k.ruangId);
        if (r) k.grup.rotation.y = atas(r) ? Math.PI : 0;
      } else if (jalan) {
        const tujuan = k.jalur[0];
        const arah = tujuan.clone().sub(k.grup.position);
        const jarak = arah.length();
        const langkah = KECEPATAN * dt;
        if (jarak > 0.001) k.grup.rotation.y = Math.atan2(arah.x, arah.z);
        if (jarak <= langkah) { k.grup.position.copy(tujuan); k.jalur.shift(); this.capai(k, tujuan); }
        else k.grup.position.add(arah.multiplyScalar(langkah / jarak));
        if (!k.jalur.length && k.hilang) {
          this.scene.remove(k.grup);
          this.karakter.delete(kunci);
          continue;
        }
      } else {
        // Diam menghadap ke meja petugas (atau arah kursinya bila sedang duduk di kursi pasien).
        const r = RUANG.find((x) => x.id === k.ruangId);
        if (k.hadapDiam !== undefined) k.grup.rotation.y = k.hadapDiam;
        else if (r) k.grup.rotation.y = atas(r) ? Math.PI : 0;
      }
      this.gerakkan(k, jalan, berhenti, dt);
    }
    this.gerakkanPintu(dt);
    this.renderer.render(this.scene, this.kamera);
  };

  /** Cari daun pintu geser di model: tiap pasangan kiri/kanan bergeser menjauhi tengahnya sejauh lebar daunnya. */
  private siapkanPintu(model: THREE.Object3D) {
    model.updateMatrixWorld(true);
    for (const nama of ['luar_pintu_masuk', 'pintu_keluar']) {
      const daun = ['kiri', 'kanan'].map((s) => model.getObjectByName(`${nama}_${s}`)).filter((o): o is THREE.Object3D => !!o);
      if (daun.length !== 2) continue;
      const kotak = daun.map((o) => new THREE.Box3().setFromObject(o));
      const pusat = kotak.map((b) => b.getCenter(new THREE.Vector3()));
      const tengah = pusat[0].clone().add(pusat[1]).multiplyScalar(0.5).setY(0);
      daun.forEach((o, i) => {
        const arah = pusat[i].clone().sub(tengah).setY(0);
        const ukuran = kotak[i].getSize(new THREE.Vector3());
        const lebar = Math.abs(arah.x) > Math.abs(arah.z) ? ukuran.x : ukuran.z;
        this.pintu.push({ daun: o, dasar: o.position.clone(), geser: arah.normalize().multiplyScalar(lebar * 0.92), tengah, buka: 0 });
      });
    }
  }

  /** Pintu otomatis: membuka saat ada orang mendekat, menutup lagi setelah semua orang menjauh. */
  private gerakkanPintu(dt: number) {
    const a = 1 - Math.exp(-dt * LAJU_PINTU);
    for (const p of this.pintu) {
      let ada = false;
      for (const k of this.karakter.values()) {
        const dx = k.grup.position.x - p.tengah.x, dz = k.grup.position.z - p.tengah.z;
        if (dx * dx + dz * dz < JARAK_BUKA_PINTU * JARAK_BUKA_PINTU) { ada = true; break; }
      }
      p.buka += ((ada ? 1 : 0) - p.buka) * a;
      p.daun.position.copy(p.dasar).addScaledVector(p.geser, p.buka);
    }
  }

  /** Jalankan acara di titik rute yang baru dicapai. */
  private capai(k: Karakter, titikRute: THREE.Vector3) {
    const a = k.acara?.get(titikRute);
    if (!a) return;
    k.acara!.delete(titikRute);
    if (a.berhenti) k.diamSampai = this.waktu + a.berhenti;
    if (a.kabar === 'pulang') k.pulang = true;
    else if (a.kabar) {
      if (a.kabar === 'keluar') k.diLuar = true;
      if (k.pemandu && !k.hilang) this.saatKabar(a.kabar);
    }
  }

  /** Saat pemandu berjalan pulang dari kasir, kamera mengikuti ke lorong dan pintu keluar. */
  private kameraPulang() {
    const pemandu = [...this.karakter.values()].find((k) => k.pemandu && !k.hilang);
    if (!pemandu?.pulang) return;
    const t = ke3d(KAMERA_PULANG);
    this.pandangTujuan.copy(t);
    this.posTujuan.copy(t).add(new THREE.Vector3(0, KAMERA_RUANG.naik, KAMERA_RUANG.mundur));
    if (this.geserTeks) {
      const kanan = t.clone().sub(this.posTujuan).normalize().cross(new THREE.Vector3(0, 1, 0)).normalize().multiplyScalar(KAMERA_RUANG.geser);
      this.posTujuan.add(kanan);
      this.pandangTujuan.add(kanan);
    }
  }

  private gerakkan(k: Karakter, jalan: boolean, berhenti: boolean, dt: number) {
    if (k.campur) {
      // Di ruang tunggu pasien duduk di kursinya; saat berhenti di loket dan di ruangan lain berdiri.
      const diKursi = k.ruangId === 'tunggu' || k.dudukDiKursi;
      const gaya = jalan ? 'jalan' : diKursi && !berhenti && !k.jalur.length && k.aksi?.duduk ? 'duduk' : 'diam';
      if (k.gaya !== gaya) {
        k.aksi?.[gaya]?.reset().fadeIn(0.3).play();
        if (k.gaya) k.aksi?.[k.gaya]?.fadeOut(0.3);
        k.gaya = gaya;
      }
      k.campur.update(dt);
      return;
    }
    // Boneka bawaan: kaki diayun dan badan sedikit memantul saat berjalan.
    k.fase += jalan ? dt * 10 : 0;
    const ayun = jalan ? Math.sin(k.fase) * 0.5 : 0;
    const kiri = k.badan.getObjectByName('kakiKiri');
    const kanan = k.badan.getObjectByName('kakiKanan');
    if (kiri) kiri.rotation.x = ayun;
    if (kanan) kanan.rotation.x = -ayun;
    k.badan.position.y = jalan ? Math.abs(Math.sin(k.fase)) * 0.04 : 0;
  }

  private ukurUlang() {
    const { clientWidth: w, clientHeight: h } = this.canvas;
    if (!w || !h) return;
    this.renderer.setSize(w, h, false);
    this.kamera.aspect = w / h;
    this.kamera.fov = w / h < 1 ? 44 : 30;
    this.kamera.updateProjectionMatrix();
    this.fokus(this.fokusRuang, this.geserTeks);
    if (!this.aktif) this.renderer.render(this.scene, this.kamera);
  }

  private readonly klik = (e: MouseEvent) => {
    const kotak = this.canvas.getBoundingClientRect();
    const titikLayar = new THREE.Vector2(((e.clientX - kotak.left) / kotak.width) * 2 - 1, -((e.clientY - kotak.top) / kotak.height) * 2 + 1);
    this.raycaster.setFromCamera(titikLayar, this.kamera);
    const kena = this.raycaster.intersectObjects(this.lantai, false)[0];
    if (kena) this.saatPilih(kena.object.userData['ruangId']);
  };

  private readonly kontekHilang = (e: Event) => {
    e.preventDefault();
    this.setAktif(false);
    this.saatGagal();
  };
}
