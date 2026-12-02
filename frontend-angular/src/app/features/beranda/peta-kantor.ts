// Scene 3D hero beranda: Kantor Pusat SIMKlinik yang "hidup".
// - Mobil lalu-lalang di jalan; sebagian masuk parkir, karyawannya turun dan berjalan ke kantor, lalu pulang lagi.
// - Karyawan juga datang berjalan kaki dari trotoar. Di dalam: duduk di meja kerja, sesekali ke pantry atau rapat.
// - Lampu rak server berkedip, kamera berputar pelan, dan sesekali mengintip ke dalam
//   (lantai 2 dan atap "luar_*" memudar seperti rumah boneka).
// Model dibuat aset-3d/buat_kantor.py (public/3d/kantor.glb); orang memakai public/3d/orang.glb.
// File ini (beserta Three.js) hanya diunduh di perangkat yang memakai mode 3D, lewat import() dinamis.
import * as THREE from 'three';
import type { GLTF } from 'three/addons/loaders/GLTFLoader.js';

export type Kualitas = 'penuh' | 'ringan';

type Titik = { x: number; z: number };
const LEBAR = 64;
const DALAM = 52;
const ke3d = (p: Titik, y = 0) => new THREE.Vector3(p.x - LEBAR / 2, y, p.z - DALAM / 2);
const acak = (a: number, b: number) => a + Math.random() * (b - a);
const pilih = <T>(d: T[]) => d[Math.floor(Math.random() * d.length)];

// ------------------------------------------------------------------ denah (sama dengan aset-3d/buat_kantor.py)
const PINTU_LUAR: Titik = { x: 27.5, z: 18.8 };
const PINTU_DALAM: Titik = { x: 27.5, z: 15.8 };
const LORONG_Z = 15.8;      // lorong utama di sisi selatan sayap utama
const LORONG_SAMPING_X = 46.8;
const JALUR_PARKIR_Z = 32.2; // jalur mobil di tengah parkir
const JALUR_KAKI_X = 31.4;   // jalan setapak dari parkir/trotoar ke pintu lobi

/** Tempat duduk / berdiri di dalam kantor. akses = rute dari pintu dalam lobi sampai tempat itu. hadap = rotasi saat diam. */
interface Tempat { id: string; jenis: 'meja' | 'rapat' | 'pantry' | 'server'; akses: Titik[]; hadap: number; duduk: boolean }
const meja = (x: number, z: number): Tempat => ({
  id: `meja-${x}-${z}`, jenis: 'meja', duduk: true, hadap: Math.PI,
  akses: [{ x: x + 1.5, z: LORONG_Z }, { x: x + 1.5, z }, { x, z }],
});
const rapat = (z: number): Tempat => ({
  id: `rapat-${z}`, jenis: 'rapat', duduk: true, hadap: Math.PI / 2,
  akses: [{ x: LORONG_SAMPING_X, z: LORONG_Z }, { x: LORONG_SAMPING_X, z: 11.8 }, { x: 48.6, z: 11.8 }, { x: 48.6, z }, { x: 49.6, z }],
});
const pantry = (x: number, hadap: number): Tempat => ({
  id: `pantry-${x}`, jenis: 'pantry', duduk: true, hadap,
  akses: [{ x: LORONG_SAMPING_X, z: LORONG_Z }, { x: LORONG_SAMPING_X, z: 23 }, { x, z: 23 }, { x, z: 24.5 }],
});
const TEMPAT: Tempat[] = [
  meja(36.5, 10.2), meja(42.5, 10.2), meja(33.5, 13.8), meja(39.5, 13.8),
  rapat(8.5), rapat(10), rapat(11.5),
  pantry(49.1, Math.PI / 2), pantry(52.6, Math.PI / 2), pantry(54.4, -Math.PI / 2),
  { id: 'server', jenis: 'server', duduk: false, hadap: Math.PI / 2,
    akses: [{ x: LORONG_SAMPING_X, z: LORONG_Z }, { x: LORONG_SAMPING_X, z: 19.6 }, { x: 48.4, z: 19.6 }] },
];

// Petak parkir kosong (titik tengah mobil). Dari jalur tengah parkir, mobil maju ke utara (baris utara)
// atau ke selatan (baris selatan). Petak lain sudah terisi mobil statis di model.
const PARKIR: Titik[] = [
  ...[14.3, 19.5, 22.1, 27.3].map((x) => ({ x, z: 27.0 })),
  ...[11.7, 16.9, 19.5, 24.7].map((x) => ({ x, z: 37.5 })),
];

// Jalan: jalur mobil lewat (masuk dan keluar dari tepi diorama).
const JALUR_LEWAT: Titik[][] = [
  [{ x: -3, z: 49.2 }, { x: 67, z: 49.2 }],
  [{ x: 67, z: 46.3 }, { x: -3, z: 46.3 }],
  [{ x: 1.8, z: 53 }, { x: 1.8, z: -3 }],
  [{ x: 4.8, z: -3 }, { x: 4.8, z: 44.6 }, { x: 5.2, z: 49.2 }, { x: 67, z: 49.2 }],
];
const MASUK_PARKIR: Titik[] = [{ x: -3, z: 49.2 }, { x: 16.5, z: 49.2 }, { x: 16.5, z: JALUR_PARKIR_Z }];
const KELUAR_PARKIR: Titik[] = [{ x: 16.5, z: JALUR_PARKIR_Z }, { x: 16.5, z: 46.3 }, { x: -3, z: 46.3 }];
// Pejalan kaki dari trotoar selatan ke pintu lobi (dan sebaliknya).
const DARI_TROTOAR = (x: number): Titik[] => [{ x, z: 42.8 }, { x: JALUR_KAKI_X, z: 42.8 }, { x: JALUR_KAKI_X, z: 20.6 }, PINTU_LUAR];

const KECEPATAN_ORANG = 1.5;
const PROTO_DI_BAWAH_TANAH = 50; // proto_mobil_* disimpan 50 m di bawah tanah di model (lihat buat_kantor.py)
const TEBAL_ASPAL = 0.05;        // permukaan jalan (0,04 m) dan parkir (0,06 m) sedikit di atas tanah
const MAKS = { penuh: { orang: 10, mobil: 9 }, ringan: { orang: 6, mobil: 6 } };
const WARNA_BAJU = ['#2f7fbf', '#3f9a5c', '#c2477a', '#d98a1c', '#7a59c2', '#5b7fbf', '#294a6e', '#e9c46a'];

// Kamera: berputar pelan mengelilingi kampus (sudut dari selatan, negatif = dari barat), lalu sesekali mengintip.
// Angka-angka ini dihitung supaya gedung, parkir, dan plaza (luar) / seluruh ruangan lantai dasar (intip) muat di
// sisi kanan teks pada layar 16:9 dan 16:10, di kedua ujung ayunan kamera. Pojok pelat boleh masuk ke balik teks.
const KAMERA_LUAR = { pandang: { x: 38, z: 28, y: 2 }, jarak: 108, tinggi: 44, azimut: -40, ayun: 8, periode: 70 };
// Mengintip bergantian: sayap utama (lobi + ruang kerja), lalu sayap samping (rapat, server, pantry).
const KAMERA_DALAM = [
  { pandang: { x: 35, z: 9.7, y: 0 }, jarak: 59, tinggi: 62, azimut: -40 },
  { pandang: { x: 51, z: 18, y: 0 }, jarak: 57, tinggi: 52, azimut: -32 },
];
const JEDA_INTIP = 26;   // detik di luar sebelum mengintip
const LAMA_INTIP = 13;   // detik melihat isi kantor
const GESER_TEKS = 0.16; // geser isi ke kanan (sebanding jarak kamera) saat teks ada di kiri

interface Orang {
  grup: THREE.Group;
  badan: THREE.Object3D;
  campur: THREE.AnimationMixer;
  aksi: Record<'jalan' | 'diam' | 'duduk', THREE.AnimationAction | undefined>;
  gaya?: 'jalan' | 'diam' | 'duduk';
  jalur: THREE.Vector3[];
  tempat: Tempat | null;          // tempat yang sedang dituju / ditempati di dalam kantor
  diamSampai: number;
  keadaan: 'datang' | 'kerja' | 'jeda' | 'pulang';
  sisaJeda: number;               // berapa kali lagi berpindah tempat sebelum pulang
  mobil: Mobil | null;            // datang dengan mobil (pulang ke mobil yang sama)
  asal: Titik[];                  // rute luar dari titik datang ke pintu lobi (dibalik saat pulang)
  hilangSetelahJalan?: boolean;
}

interface Mobil {
  grup: THREE.Object3D;
  jalur: THREE.Vector3[];
  kecepatan: number;
  mundur: boolean;
  skala: number;                  // tumbuh saat muncul, mengecil saat hilang di tepi diorama
  hilangDiUjung: boolean;
  petak?: (typeof PARKIR)[number];
  saatSampai?: () => void;
}

export class PetaKantor {
  private readonly renderer: THREE.WebGLRenderer;
  private readonly scene = new THREE.Scene();
  private readonly kamera = new THREE.PerspectiveCamera(30, 1, 1, 500);
  private readonly jam = new THREE.Clock();
  private readonly amati: ResizeObserver;
  private aktif = true;
  private frame = 0;
  private waktu = 0;
  private geserTeks = true;

  private readonly luar: THREE.Mesh[] = [];
  private readonly led: THREE.MeshStandardMaterial[] = [];
  private pudar = 1;
  private intip = 0;           // 0 = di luar, 1 = mengintip ke dalam (dihaluskan)
  private readonly posKamera = new THREE.Vector3();
  private readonly pandang = new THREE.Vector3();

  private protoMobil: THREE.Object3D[] = [];
  private modelOrang: GLTF | null = null;
  private salinKerangka: ((o: THREE.Object3D) => THREE.Object3D) | null = null;
  private readonly orang: Orang[] = [];
  private readonly mobil: Mobil[] = [];
  private readonly petakTerpakai = new Set<string>();
  private readonly tempatTerpakai = new Set<string>();
  private tungguMobil = 1;
  private tungguDatang = 2;
  private tungguParkir = 6;

  /** Selesai saat model sudah dimuat (atau gagal): halaman baru menampilkan scene sesudahnya. */
  readonly siap: Promise<void>;

  constructor(private readonly canvas: HTMLCanvasElement, private readonly kualitas: Kualitas, private readonly saatGagal: () => void) {
    const penuh = kualitas === 'penuh';
    this.renderer = new THREE.WebGLRenderer({ canvas, antialias: penuh, alpha: true, powerPreference: penuh ? 'high-performance' : 'low-power' });
    this.renderer.setPixelRatio(Math.min(window.devicePixelRatio, penuh ? 2 : 1.25));
    this.renderer.shadowMap.enabled = penuh;
    this.renderer.shadowMap.type = THREE.PCFSoftShadowMap;
    this.renderer.outputColorSpace = THREE.SRGBColorSpace;
    canvas.addEventListener('webglcontextlost', this.kontekHilang);

    this.scene.fog = new THREE.Fog(0xf1f7f6, 150, 300);
    this.scene.add(new THREE.HemisphereLight(0xffffff, 0xdde8e6, penuh ? 1.5 : 2.1));
    const matahari = new THREE.DirectionalLight(0xfff6ec, penuh ? 2.2 : 1.4);
    matahari.position.set(-30, 50, 36);
    if (penuh) {
      matahari.castShadow = true;
      matahari.shadow.mapSize.set(4096, 4096);
      matahari.shadow.bias = -0.0005;
      matahari.shadow.normalBias = 0.04;
      Object.assign(matahari.shadow.camera, { left: -40, right: 40, top: 36, bottom: -36, far: 160 });
    }
    this.scene.add(matahari);
    const halaman = new THREE.Mesh(new THREE.PlaneGeometry(400, 400), new THREE.MeshBasicMaterial({ color: 0xf1f7f6 }));
    halaman.rotation.x = -Math.PI / 2;
    halaman.position.y = -0.85;
    this.scene.add(halaman);

    this.aturKamera(0, true);
    this.amati = new ResizeObserver(() => this.ukurUlang());
    this.amati.observe(canvas);
    this.ukurUlang();
    this.siap = this.muatModel();
    this.putar();
  }

  setAktif(aktif: boolean) {
    if (aktif === this.aktif) return;
    this.aktif = aktif;
    if (aktif) { this.jam.getDelta(); this.putar(); } else cancelAnimationFrame(this.frame);
  }

  /** Di layar lebar teks ada di kiri: isi scene digeser ke kanan. */
  setGeserTeks(geser: boolean) { this.geserTeks = geser; }

  hancurkan() {
    cancelAnimationFrame(this.frame);
    this.amati.disconnect();
    this.canvas.removeEventListener('webglcontextlost', this.kontekHilang);
    this.scene.traverse((o) => {
      const m = o as THREE.Mesh;
      m.geometry?.dispose();
      const b = m.material as THREE.Material | THREE.Material[] | undefined;
      for (const x of Array.isArray(b) ? b : b ? [b] : []) x.dispose();
    });
    this.renderer.dispose();
  }

  // ------------------------------------------------------------------ muat model
  private async muatModel() {
    try {
      const [{ GLTFLoader }, { MeshoptDecoder }, { clone }] = await Promise.all([
        import('three/addons/loaders/GLTFLoader.js'),
        import('three/addons/libs/meshopt_decoder.module.js'),
        import('three/addons/utils/SkeletonUtils.js'),
      ]);
      const loader = new GLTFLoader().setMeshoptDecoder(MeshoptDecoder);
      const [kantor, orang] = await Promise.all([loader.loadAsync('/3d/kantor.glb'), loader.loadAsync('/3d/orang.glb')]);
      const penuh = this.kualitas === 'penuh';
      kantor.scene.traverse((o) => {
        const m = o as THREE.Mesh;
        if (!m.isMesh) return;
        m.castShadow = m.receiveShadow = penuh;
        if (/^luar_/.test(o.name) || /^luar_/.test(o.parent?.name ?? '')) {
          const b = (m.material as THREE.MeshStandardMaterial).clone();
          b.userData['alpha'] = b.opacity;
          b.transparent = true;
          m.material = b;
          this.luar.push(m);
        }
        const bahan = m.material as THREE.MeshStandardMaterial;
        if (/^led_/.test(bahan.name) && !this.led.includes(bahan)) this.led.push(bahan);
      });
      this.protoMobil = ['proto_mobil_0', 'proto_mobil_1', 'proto_mobil_2', 'proto_mobil_3', 'proto_mobil_4', 'proto_mobil_5']
        .map((n) => kantor.scene.getObjectByName(n)).filter((o): o is THREE.Object3D => !!o);
      for (const p of this.protoMobil) p.removeFromParent();
      this.scene.add(kantor.scene);
      this.modelOrang = orang;
      this.salinKerangka = clone;
      this.isiAwal();
    } catch (e) {
      console.warn('kantor.glb gagal dimuat.', e);
      this.saatGagal();
    }
  }

  /** Supaya kantor tidak kosong saat pertama dilihat: beberapa karyawan sudah duduk, beberapa mobil di jalan. */
  private isiAwal() {
    for (const t of [TEMPAT[0], TEMPAT[3], TEMPAT[4]]) {
      const o = this.buatOrang(DARI_TROTOAR(acak(40, 60)), null);
      o.grup.position.copy(ke3d(t.akses.at(-1)!));
      o.tempat = t;
      this.tempatTerpakai.add(t.id);
      o.keadaan = 'kerja';
      o.diamSampai = this.waktu + acak(6, 20);
    }
    for (let i = 0; i < 4; i++) {
      const m = this.mobilLewat();
      if (m) for (let k = 0; k < 8 + i * 14; k++) this.gerakMobil(m, 0.1); // sebar di sepanjang jalan, belum sampai ujung
    }
  }

  // ------------------------------------------------------------------ orang
  private buatOrang(asal: Titik[], mobil: Mobil | null): Orang {
    const grup = new THREE.Group();
    const badan = this.salinKerangka!(this.modelOrang!.scene);
    const baju = new THREE.Color(pilih(WARNA_BAJU));
    badan.traverse((x) => {
      const m = x as THREE.Mesh;
      if (!m.isMesh) return;
      m.castShadow = this.kualitas === 'penuh';
      const b = m.material as THREE.MeshStandardMaterial;
      if (/baju/i.test(b.name)) { m.material = b.clone(); (m.material as THREE.MeshStandardMaterial).color.copy(baju); }
    });
    grup.add(badan);
    this.scene.add(grup);
    const campur = new THREE.AnimationMixer(badan);
    const klip = (n: string) => this.modelOrang!.animations.find((a) => a.name === n);
    const aksi = { jalan: undefined, diam: undefined, duduk: undefined } as Orang['aksi'];
    for (const n of ['jalan', 'diam', 'duduk'] as const) { const k = klip(n); if (k) aksi[n] = campur.clipAction(k); }
    const o: Orang = { grup, badan, campur, aksi, jalur: [], tempat: null, diamSampai: 0, keadaan: 'datang',
      sisaJeda: Math.floor(acak(1, 3)), mobil, asal };
    grup.position.copy(ke3d(asal[0]));
    this.orang.push(o);
    return o;
  }

  /** Rute dari tempat sekarang (atau titik luar) ke tempat baru di dalam kantor, selalu lewat lorong. */
  private ruteKe(o: Orang, tujuan: Tempat): THREE.Vector3[] {
    const balik = o.tempat ? [...o.tempat.akses].reverse().slice(1) : [];
    return [...balik, PINTU_DALAM, ...tujuan.akses].map((t) => ke3d(t));
  }

  private tempatKosong(jenis: Tempat['jenis'][]) {
    const bisa = TEMPAT.filter((t) => jenis.includes(t.jenis) && !this.tempatTerpakai.has(t.id));
    return bisa.length ? pilih(bisa) : null;
  }

  private datangkan(o: Orang) {
    const t = this.tempatKosong(['meja']) ?? this.tempatKosong(['rapat', 'pantry']);
    if (!t) { this.pulangkan(o); return; }
    this.tempatTerpakai.add(t.id);
    o.jalur = [...o.asal.slice(1).map((p) => ke3d(p)), ke3d(PINTU_DALAM), ...t.akses.map((p) => ke3d(p))];
    o.tempat = t;
    o.keadaan = 'datang';
  }

  private pulangkan(o: Orang) {
    if (o.tempat) this.tempatTerpakai.delete(o.tempat.id);
    const balik = o.tempat ? [...o.tempat.akses].reverse().slice(1) : [];
    o.jalur = [...balik, PINTU_DALAM, ...[...o.asal].reverse()].map((p) => ke3d(p));
    o.tempat = null;
    o.keadaan = 'pulang';
  }

  private langkahOrang(o: Orang, dt: number) {
    const berhenti = o.diamSampai > this.waktu;
    if (!o.jalur.length && !berhenti) {
      // Sampai tujuan atau selesai duduk: putuskan langkah berikutnya.
      if (o.keadaan === 'pulang') { this.selesaiPulang(o); return; }
      if (o.keadaan === 'datang') { o.keadaan = 'kerja'; o.diamSampai = this.waktu + acak(16, 30); }
      else if (o.sisaJeda-- > 0) {
        // Pindah sebentar ke pantry / rapat / server, lalu kembali ke meja (atau tempat lain yang kosong).
        const t = this.tempatKosong(o.tempat?.jenis === 'meja' ? ['pantry', 'rapat', 'server'] : ['meja']);
        if (t) {
          this.tempatTerpakai.delete(o.tempat!.id);
          this.tempatTerpakai.add(t.id);
          o.jalur = this.ruteKe(o, t);
          o.tempat = t;
          o.keadaan = 'datang';
        } else o.diamSampai = this.waktu + acak(8, 14);
      } else this.pulangkan(o);
    }
    const jalan = o.jalur.length > 0 && !berhenti;
    if (jalan) {
      const tujuan = o.jalur[0];
      const arah = tujuan.clone().sub(o.grup.position);
      const jarak = arah.length();
      const langkah = KECEPATAN_ORANG * dt;
      if (jarak > 0.001) o.grup.rotation.y = Math.atan2(arah.x, arah.z);
      if (jarak <= langkah) { o.grup.position.copy(tujuan); o.jalur.shift(); }
      else o.grup.position.addScaledVector(arah, langkah / jarak);
    } else if (o.tempat && !o.jalur.length) {
      o.grup.rotation.y = o.tempat.hadap;
    }
    const gaya = jalan ? 'jalan' : o.tempat?.duduk && !o.jalur.length && o.keadaan !== 'pulang' ? 'duduk' : 'diam';
    if (o.gaya !== gaya) {
      o.aksi[gaya]?.reset().fadeIn(0.3).play();
      if (o.gaya) o.aksi[o.gaya]?.fadeOut(0.3);
      o.gaya = gaya;
    }
    o.campur.update(dt);
  }

  private selesaiPulang(o: Orang) {
    this.scene.remove(o.grup);
    this.orang.splice(this.orang.indexOf(o), 1);
    if (o.mobil) this.mobilPergi(o.mobil);
  }

  // ------------------------------------------------------------------ mobil
  private buatMobil(jalur: Titik[], kecepatan: number, hilangDiUjung: boolean): Mobil | null {
    if (!this.protoMobil.length) return null;
    // Prototipe membawa transformasi dari kompresi meshopt (geser + skala) ditambah -50 m (disimpan di bawah tanah).
    // Jangan ditimpa: bungkus dalam grup, kembalikan ke permukaan tanah, lalu posisi/arah/skala diatur pada grup.
    const grup = new THREE.Group();
    const badan = pilih(this.protoMobil).clone();
    badan.position.y += PROTO_DI_BAWAH_TANAH + TEBAL_ASPAL;
    grup.add(badan);
    grup.traverse((x) => { const m = x as THREE.Mesh; if (m.isMesh) m.castShadow = this.kualitas === 'penuh'; });
    this.scene.add(grup);
    const m: Mobil = { grup, jalur: jalur.map((p) => ke3d(p)), kecepatan, mundur: false, skala: 0.01, hilangDiUjung };
    grup.position.copy(m.jalur.shift()!);
    this.arahkan(m, m.jalur[0]);
    this.mobil.push(m);
    return m;
  }

  private mobilLewat() {
    const lewat = this.mobil.filter((m) => !m.petak).length;
    if (lewat >= MAKS[this.kualitas].mobil) return null;
    return this.buatMobil(pilih(JALUR_LEWAT), acak(6.5, 9.5), true);
  }

  /** Mobil masuk parkir; setelah parkir, karyawannya turun dan berjalan ke kantor. */
  private mobilParkir() {
    if (this.orang.length >= MAKS[this.kualitas].orang) return;
    const kosong = PARKIR.filter((p) => !this.petakTerpakai.has(`${p.x}-${p.z}`));
    if (!kosong.length) return;
    const petak = pilih(kosong);
    this.petakTerpakai.add(`${petak.x}-${petak.z}`);
    const ujung = { x: petak.x, z: petak.z };
    const m = this.buatMobil([...MASUK_PARKIR, { x: petak.x, z: JALUR_PARKIR_Z }, ujung], 6, false);
    if (!m) return;
    m.petak = petak;
    m.saatSampai = () => {
      // Turun di sisi kanan mobil, berjalan lewat jalur parkir dan jalan setapak ke pintu lobi.
      const turun = { x: petak.x + 1.2, z: petak.z };
      const asal = [turun, { x: petak.x + 1.2, z: JALUR_PARKIR_Z }, { x: JALUR_KAKI_X, z: JALUR_PARKIR_Z }, { x: JALUR_KAKI_X, z: 20.6 }, PINTU_LUAR];
      this.datangkan(this.buatOrang(asal, m));
    };
  }

  private mobilPergi(m: Mobil) {
    const p = m.petak!;
    m.mundur = true;
    m.jalur = [ke3d({ x: p.x, z: JALUR_PARKIR_Z })];
    m.saatSampai = () => {
      m.mundur = false;
      m.jalur = [{ x: p.x, z: JALUR_PARKIR_Z }, ...KELUAR_PARKIR].map((t) => ke3d(t));
      m.hilangDiUjung = true;
      m.saatSampai = undefined;
      this.petakTerpakai.delete(`${p.x}-${p.z}`);
      m.petak = undefined;
    };
  }

  private arahkan(m: Mobil, ke: THREE.Vector3 | undefined) {
    if (!ke) return;
    const dx = ke.x - m.grup.position.x, dz = ke.z - m.grup.position.z;
    if (Math.abs(dx) + Math.abs(dz) < 1e-4) return;
    // Model mobil menghadap +x; saat mundur, bagian depan menghadap berlawanan dengan arah gerak.
    m.grup.rotation.y = Math.atan2(-dz, dx) + (m.mundur ? Math.PI : 0);
  }

  private gerakMobil(m: Mobil, dt: number) {
    const tujuan = m.jalur[0];
    if (tujuan) {
      this.arahkan(m, tujuan);
      const arah = tujuan.clone().sub(m.grup.position);
      const jarak = arah.length();
      const v = m.mundur ? 2 : m.kecepatan;
      if (jarak <= v * dt) {
        m.grup.position.copy(tujuan);
        m.jalur.shift();
        if (!m.jalur.length) m.saatSampai?.();
      } else m.grup.position.addScaledVector(arah, (v * dt) / jarak);
    }
    // Muncul dan hilang di tepi diorama dengan membesar / mengecil, supaya tidak tiba-tiba.
    const tepi = Math.max(Math.abs(m.grup.position.x) - LEBAR / 2, Math.abs(m.grup.position.z) - DALAM / 2);
    const target = tepi > 0.5 ? Math.max(0.01, 1 - tepi / 2.5) : 1;
    m.skala += (target - m.skala) * Math.min(1, dt * 8);
    m.grup.scale.setScalar(m.skala);
    if (m.hilangDiUjung && !m.jalur.length) {
      this.scene.remove(m.grup);
      this.mobil.splice(this.mobil.indexOf(m), 1);
    }
  }

  // ------------------------------------------------------------------ kamera
  private aturKamera(dt: number, langsung = false) {
    // Siklus: di luar (berputar pelan) lalu mengintip ke dalam, berulang.
    const panjang = JEDA_INTIP + LAMA_INTIP;
    const siklus = this.waktu % panjang;
    const mauIntip = this.luar.length > 0 && siklus > JEDA_INTIP ? 1 : 0;
    // Ganti sayap yang diintip di tengah fase luar (saat kamera jauh), supaya tidak ada lompatan.
    const dalam = KAMERA_DALAM[Math.floor((this.waktu + JEDA_INTIP / 2) / panjang) % KAMERA_DALAM.length];
    this.intip += (mauIntip - this.intip) * (langsung ? 1 : 1 - Math.exp(-dt * 1.1));
    const i = this.intip;
    const az = THREE.MathUtils.degToRad(KAMERA_LUAR.azimut + Math.sin((this.waktu / KAMERA_LUAR.periode) * Math.PI * 2) * KAMERA_LUAR.ayun);
    const azimut = THREE.MathUtils.lerp(az, THREE.MathUtils.degToRad(dalam.azimut), i);
    const tinggi = THREE.MathUtils.degToRad(THREE.MathUtils.lerp(KAMERA_LUAR.tinggi, dalam.tinggi, i));
    const jarak = THREE.MathUtils.lerp(KAMERA_LUAR.jarak, dalam.jarak, i) * Math.max(1, 16 / 9 / this.kamera.aspect);
    const p = KAMERA_LUAR.pandang, q = dalam.pandang;
    const target = ke3d({ x: THREE.MathUtils.lerp(p.x, q.x, i), z: THREE.MathUtils.lerp(p.z, q.z, i) }, THREE.MathUtils.lerp(p.y, q.y, i));
    const arah = new THREE.Vector3(Math.sin(azimut) * Math.cos(tinggi), Math.sin(tinggi), Math.cos(azimut) * Math.cos(tinggi));
    this.posKamera.copy(target).addScaledVector(arah, jarak);
    this.pandang.copy(target);
    if (this.geserTeks) {
      // Geser sejajar layar ke kiri (isi tampak bergeser ke kanan) sebanding jarak kamera.
      const kanan = new THREE.Vector3().subVectors(this.pandang, this.posKamera).cross(new THREE.Vector3(0, 1, 0)).normalize();
      const geser = kanan.multiplyScalar(-GESER_TEKS * jarak);
      this.posKamera.add(geser);
      this.pandang.add(geser);
    }
    this.kamera.position.copy(this.posKamera);
    this.kamera.lookAt(this.pandang);
    // Lantai 2 dan atap memudar saat mengintip.
    const pudar = 1 - THREE.MathUtils.smoothstep(i, 0.25, 0.75);
    if (Math.abs(pudar - this.pudar) > 0.002 || langsung) {
      this.pudar = pudar;
      for (const m of this.luar) {
        const b = m.material as THREE.MeshStandardMaterial;
        b.opacity = pudar * (b.userData['alpha'] ?? 1);
        b.depthWrite = pudar > 0.97;
        m.visible = pudar > 0.02;
      }
    }
  }

  // ------------------------------------------------------------------ loop
  private readonly putar = () => {
    if (!this.aktif) return;
    this.frame = requestAnimationFrame(this.putar);
    const dt = Math.min(this.jam.getDelta(), 0.1);
    this.waktu += dt;
    this.aturKamera(dt);

    if (this.modelOrang) {
      if ((this.tungguMobil -= dt) <= 0) { this.mobilLewat(); this.tungguMobil = acak(1.6, 3.4); }
      if ((this.tungguParkir -= dt) <= 0) { this.mobilParkir(); this.tungguParkir = acak(10, 16); }
      if ((this.tungguDatang -= dt) <= 0) {
        if (this.orang.length < MAKS[this.kualitas].orang) {
          const x = pilih([14, 22, 44, 56]);
          this.datangkan(this.buatOrang(DARI_TROTOAR(x), null));
        }
        this.tungguDatang = acak(9, 15);
      }
    }
    for (const m of [...this.mobil]) this.gerakMobil(m, dt);
    for (const o of [...this.orang]) this.langkahOrang(o, dt);
    // Lampu rak server berkedip bergantian.
    this.led.forEach((b, k) => { b.emissiveIntensity = 0.4 + 0.6 * (Math.sin(this.waktu * (3 + k) + k * 2) > 0.2 ? 1 : 0.15); });
    this.renderer.render(this.scene, this.kamera);
  };

  private ukurUlang() {
    const { clientWidth: w, clientHeight: h } = this.canvas;
    if (!w || !h) return;
    this.renderer.setSize(w, h, false);
    this.kamera.aspect = w / h;
    this.kamera.fov = w / h < 1 ? 44 : 30;
    this.kamera.updateProjectionMatrix();
    this.aturKamera(0, true);
    if (!this.aktif) this.renderer.render(this.scene, this.kamera);
  }

  private readonly kontekHilang = (e: Event) => {
    e.preventDefault();
    this.setAktif(false);
    this.saatGagal();
  };
}
