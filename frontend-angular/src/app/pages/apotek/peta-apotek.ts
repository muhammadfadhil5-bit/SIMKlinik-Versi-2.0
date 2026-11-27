// Scene 3D hero halaman apotek: toko Apotek SIMKlinik yang "hidup".
// - Pembeli datang dari trotoar, masuk lewat pintu kaca geser, kadang melihat-lihat rak, menunggu di kursi bila
//   meja penuh, dilayani apoteker di meja, lalu pulang.
// - Seorang apoteker bolak-balik mengambil obat dari rak ke meja.
// - Ojol berhenti di depan apotek, pengemudinya mengambil pesanan online di meja, lalu pergi.
// - Tanda tambah hijau di depan apotek menyala berdenyut. Kamera berayun pelan.
// Model dibuat aset-3d/buat_apotek.py (public/3d/apotek.glb); orang memakai public/3d/orang.glb.
// File ini (beserta Three.js) hanya diunduh di perangkat yang memakai mode 3D, lewat import() dinamis.
import * as THREE from 'three';
import type { GLTF } from 'three/addons/loaders/GLTFLoader.js';

export type Kualitas = 'penuh' | 'ringan';

type Titik = { x: number; z: number };
const LEBAR = 18;
const DALAM = 16;
const ke3d = (p: Titik, y = 0) => new THREE.Vector3(p.x - LEBAR / 2, y, p.z - DALAM / 2);
const acak = (a: number, b: number) => a + Math.random() * (b - a);
const pilih = <T>(d: T[]) => d[Math.floor(Math.random() * d.length)];

// ------------------------------------------------------------------ denah (sama dengan aset-3d/buat_apotek.py)
const PINTU_LUAR: Titik = { x: 6, z: 10.9 };
const PINTU_DALAM: Titik = { x: 6, z: 9.3 };
const LORONG: Titik = { x: 6.8, z: 7.2 };           // titik tengah area pembeli, di kanan gondola
const TROTOAR_Z = 11.6;
const LAJUR = { timur: 14.8, barat: 16.7 };          // lajur jalan: ke timur (dekat apotek) dan ke barat
const TROTOAR_SEBERANG_Z = 18.6;
// Batas blok jalan di model (ruko tetangga, gedung belakang, trotoar seberang). Pejalan kaki dan kendaraan
// muncul / hilang di tepi ini dengan membesar / mengecil.
const DX1 = -16;
const DX2 = 34;
/** Seberapa jauh titik (x three.js) melewati tepi blok, dalam meter (negatif = masih di dalam). */
const lewatTepi = (x3: number) => { const x = x3 + LEBAR / 2; return Math.max(DX1 - x, x - DX2); };
const PARKIR_OJOL: Titik = { x: 10.8, z: 13.2 };

/** Kasir di depan meja (pembeli berdiri menghadap utara). Setiap pembeli wajib membayar di sini sebelum pulang. */
const LOKET: Titik[] = [{ x: 8.6, z: 6.05 }, { x: 11.4, z: 6.05 }];
const AMBIL_ONLINE: Titik = { x: 13.2, z: 6.05 };
/** Kursi tunggu kosong (kursi paling kiri sudah diduduki figuran di model). */
const KURSI: Titik[] = [{ x: 3.33, z: 9.1 }, { x: 3.87, z: 9.1 }, { x: 4.41, z: 9.1 }];
/** Tempat melihat-lihat: depan gondola (menghadap utara) dan rak dinding kanan (menghadap timur). */
const LIHAT: { p: Titik; hadap: number }[] = [
  { p: { x: 3.4, z: 7.3 }, hadap: Math.PI }, { p: { x: 4.6, z: 7.3 }, hadap: Math.PI },
  { p: { x: 15.4, z: 7.8 }, hadap: Math.PI / 2 }, { p: { x: 15.4, z: 9.0 }, hadap: Math.PI / 2 },
];
/** Apoteker yang berjalan: rak di dinding belakang dan titik di belakang meja. */
const RAK_BELAKANG = [4.9, 7.5, 10.1, 12.7, 15.2].map((x) => ({ x, z: 1.95 }));
const BELAKANG_MEJA: Titik[] = [{ x: 10.0, z: 4.35 }, { x: 13.2, z: 4.35 }, { x: 7.3, z: 4.35 }];
const JALUR_APOTEKER_Z = 3.2;

const KECEPATAN_ORANG = 1.35;
const PROTO_DI_BAWAH_TANAH = 50;     // proto_motor_* disimpan 50 m di bawah tanah di model
const TEBAL_ASPAL = 0.0;
const MAKS = { penuh: 7, ringan: 5 };          // pembeli di toko
const MAKS_LEWAT = { penuh: 6, ringan: 3 };     // pejalan kaki yang sekadar lewat
const MAKS_KENDARAAN = { penuh: 7, ringan: 4 };
const WARNA_BAJU = ['#2f7fbf', '#c2477a', '#d98a1c', '#7a59c2', '#5b7fbf', '#e9c46a', '#3f9a5c', '#8a5a44'];
const HIJAU_OJOL = '#2fa84f';

// Kamera awal sama dengan KAMERA di buat_apotek.py (poster): titik pandang, sudut dari selatan, sudut tinggi, jarak.
// Diorama memenuhi latar hero (seperti beranda): pada layar 16:9 toko tampil utuh di sisi kanan teks.
const KAMERA = { pandang: { x: 10.0, z: 7.0, y: 0.6 }, azimut: -30, tinggi: 38, jarak: 70, ayun: 6, periode: 46 };
const GESER_TEKS = 0.3; // geser isi ke kanan (sebanding jarak kamera) saat teks ada di kiri
// Kamera dekat: zoom ke dalam toko selama satu pembeli (pembeli yang "diikuti") belanja dan membayar di kasir.
// Dari depan dan agak tinggi, supaya ruko tetangga tidak menghalangi pandangan ke dalam toko.
const KAMERA_DEKAT = { pandang: { x: 10.0, z: 6.4, y: 0.4 }, azimut: -8, tinggi: 55, jarak: 28 };
const JEDA_ZOOM = 9;       // detik di kamera luar sebelum mencari pembeli berikutnya untuk diikuti

interface Orang {
  grup: THREE.Group;
  campur: THREE.AnimationMixer;
  aksi: Record<'jalan' | 'diam' | 'duduk', THREE.AnimationAction | undefined>;
  gaya?: 'jalan' | 'diam' | 'duduk';
  jalur: THREE.Vector3[];
  diamSampai: number;
  hadap?: number;                  // arah saat diam
  duduk: boolean;
  /** Tahap pembeli: datang -> (lihat) -> (tunggu di kursi) -> loket -> dilayani -> pulang. */
  tahap: 'datang' | 'lihat' | 'tunggu' | 'keLoket' | 'dilayani' | 'pulang' | 'apoteker' | 'ojol' | 'lewat';
  loket?: number;
  kursi?: number;
  ojol?: Ojol;
  /** Pembeli yang sedang diikuti kamera (zoom masuk saat ia masuk toko, zoom keluar saat ia pulang). */
  diikuti?: boolean;
  kantong?: THREE.Object3D;
  ojolPulang?: boolean;
}

interface Ojol {
  grup: THREE.Group;
  isi: THREE.Object3D;
  kosong: THREE.Object3D;
  jalur: THREE.Vector3[];
  skala: number;
  saatSampai?: () => void;
  hilangDiUjung: boolean;
  kecepatan: number;
}

export class PetaApotek {
  private readonly renderer: THREE.WebGLRenderer;
  private readonly scene = new THREE.Scene();
  private readonly kamera = new THREE.PerspectiveCamera(30, 1, 1, 300);
  private readonly jam = new THREE.Clock();
  private readonly amati: ResizeObserver;
  private aktif = true;
  private frame = 0;
  private waktu = 0;
  private geserTeks = true;

  private readonly led: THREE.MeshStandardMaterial[] = [];
  private readonly pintu: { daun: THREE.Object3D; dasar: THREE.Vector3; geser: THREE.Vector3; tengah: THREE.Vector3; buka: number }[] = [];
  private protoIsi: THREE.Object3D | null = null;
  private protoMobil: THREE.Object3D[] = [];
  private protoKosong: THREE.Object3D | null = null;
  private modelOrang: GLTF | null = null;
  private salinKerangka: ((o: THREE.Object3D) => THREE.Object3D) | null = null;
  private readonly orang: Orang[] = [];
  private readonly ojol: Ojol[] = [];
  private readonly loketTerpakai: (Orang | null)[] = LOKET.map(() => null);
  private readonly kursiTerpakai: (Orang | null)[] = KURSI.map(() => null);
  private ojolParkir = false;
  private tungguPembeli = 1;
  private tungguOjol = 7;
  private tungguLewat = 3;
  private tungguPejalan = 1.5;
  private diikuti: Orang | null = null;
  private zoom = 0;                 // 0 = kamera luar, 1 = kamera dekat (dihaluskan)
  private cariDiikutiSetelah = 4;   // waktu (detik) paling cepat mencari pembeli baru untuk diikuti
  private keluarSejak = -1;         // waktu pembeli yang diikuti keluar dari pintu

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

    this.scene.add(new THREE.HemisphereLight(0xffffff, 0xdde8e6, penuh ? 1.6 : 2.2));
    const matahari = new THREE.DirectionalLight(0xfff6ec, penuh ? 2.0 : 1.3);
    matahari.position.set(-12, 22, 16);
    if (penuh) {
      matahari.castShadow = true;
      matahari.shadow.mapSize.set(2048, 2048);
      matahari.shadow.bias = -0.0005;
      matahari.shadow.normalBias = 0.02;
      Object.assign(matahari.shadow.camera, { left: -14, right: 14, top: 12, bottom: -12, far: 70 });
    }
    this.scene.add(matahari);

    this.aturKamera();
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
  setGeserTeks(geser: boolean) { this.geserTeks = geser; this.aturKamera(); }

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
      const [apotek, orang] = await Promise.all([loader.loadAsync('/3d/apotek.glb'), loader.loadAsync('/3d/orang.glb')]);
      const penuh = this.kualitas === 'penuh';
      apotek.scene.traverse((o) => {
        const m = o as THREE.Mesh;
        if (!m.isMesh) return;
        m.castShadow = m.receiveShadow = penuh;
        const bahan = m.material as THREE.MeshStandardMaterial;
        if (/^led_/.test(bahan.name) && !this.led.includes(bahan)) this.led.push(bahan);
      });
      this.protoIsi = apotek.scene.getObjectByName('proto_motor_isi') ?? null;
      this.protoKosong = apotek.scene.getObjectByName('proto_motor_kosong') ?? null;
      this.protoIsi?.removeFromParent();
      this.protoMobil = [0, 1, 2, 3].map((i) => apotek.scene.getObjectByName(`proto_mobil_${i}`)).filter((o): o is THREE.Object3D => !!o);
      for (const p of this.protoMobil) p.removeFromParent();
      this.protoKosong?.removeFromParent();
      this.scene.add(apotek.scene);
      this.siapkanPintu(apotek.scene);
      this.modelOrang = orang;
      this.salinKerangka = clone;
      this.isiAwal();
    } catch (e) {
      console.warn('apotek.glb gagal dimuat.', e);
      this.saatGagal();
    }
  }

  /** Supaya toko tidak kosong saat pertama dilihat: apoteker bekerja, satu pembeli sedang dilayani, satu melihat rak. */
  private isiAwal() {
    const apt = this.buatOrang(BELAKANG_MEJA[0], '#38b2ad');
    apt.tahap = 'apoteker';
    apt.hadap = 0;
    apt.diamSampai = this.waktu + 2;
    const p = this.buatOrang(LOKET[0], pilih(WARNA_BAJU));
    this.loketTerpakai[0] = p;
    p.loket = 0;
    p.tahap = 'dilayani';
    p.hadap = Math.PI;
    p.diamSampai = this.waktu + acak(3, 5);
    // Pembeli yang sudah dekat pintu: kamera segera punya seseorang untuk diikuti.
    const d = this.buatOrang({ x: PINTU_LUAR.x - 8, z: TROTOAR_Z }, pilih(WARNA_BAJU));
    this.ke(d, [{ x: PINTU_LUAR.x, z: TROTOAR_Z }, PINTU_LUAR, PINTU_DALAM]);
    d.tahap = 'datang';
    const l = LIHAT[2];
    const q = this.buatOrang(l.p, pilih(WARNA_BAJU));
    q.tahap = 'lihat';
    q.hadap = l.hadap;
    q.diamSampai = this.waktu + acak(3, 6);
  }

  // ------------------------------------------------------------------ orang
  private buatOrang(di: Titik, warnaBaju: string): Orang {
    const grup = new THREE.Group();
    const badan = this.salinKerangka!(this.modelOrang!.scene);
    const baju = new THREE.Color(warnaBaju);
    badan.traverse((x) => {
      const m = x as THREE.Mesh;
      if (!m.isMesh) return;
      m.castShadow = this.kualitas === 'penuh';
      const b = m.material as THREE.MeshStandardMaterial;
      if (/baju/i.test(b.name)) { m.material = b.clone(); (m.material as THREE.MeshStandardMaterial).color.copy(baju); }
    });
    grup.add(badan);
    grup.position.copy(ke3d(di));
    this.scene.add(grup);
    const campur = new THREE.AnimationMixer(badan);
    const aksi = { jalan: undefined, diam: undefined, duduk: undefined } as Orang['aksi'];
    for (const n of ['jalan', 'diam', 'duduk'] as const) {
      const k = this.modelOrang!.animations.find((a) => a.name === n);
      if (k) aksi[n] = campur.clipAction(k);
    }
    const o: Orang = { grup, campur, aksi, jalur: [], diamSampai: 0, duduk: false, tahap: 'datang' };
    this.orang.push(o);
    return o;
  }

  private ke(o: Orang, titik: Titik[]) {
    o.jalur = titik.map((t) => ke3d(t));
    o.duduk = false;
    o.hadap = undefined;
  }

  /** Pembeli baru datang dari ujung trotoar, menuju pintu. */
  private datangkanPembeli() {
    const pembeli = this.orang.filter((o) => o.tahap !== 'apoteker' && o.tahap !== 'lewat' && o.tahap !== 'ojol');
    if (pembeli.length >= MAKS[this.kualitas]) return;
    const dariKiri = Math.random() < 0.5;
    const o = this.buatOrang({ x: dariKiri ? DX1 - 1 : DX2 + 1, z: TROTOAR_Z }, pilih(WARNA_BAJU));
    this.ke(o, [{ x: PINTU_LUAR.x, z: TROTOAR_Z }, PINTU_LUAR, PINTU_DALAM]);
    o.tahap = 'datang';
  }

  /** Setelah masuk / selesai melihat: ke loket yang kosong, atau duduk menunggu, atau melihat rak dulu. */
  private aturPembeli(o: Orang) {
    if (o.tahap === 'datang' && (o.diikuti || Math.random() < 0.45)) {
      const l = pilih(LIHAT);
      this.ke(o, [LORONG, l.p]);
      o.tahap = 'lihat';
      o.hadap = l.hadap;
      o.diamSampai = this.waktu + 0; // diam dihitung setelah sampai
      return;
    }
    const i = this.loketTerpakai.indexOf(null);
    if (i >= 0) {
      this.loketTerpakai[i] = o;
      if (o.kursi !== undefined) { this.kursiTerpakai[o.kursi] = null; o.kursi = undefined; }
      const dariKursi = o.tahap === 'tunggu';
      this.ke(o, [...(dariKursi ? [{ x: o.grup.position.x + LEBAR / 2, z: 8.3 }] : []), LORONG, LOKET[i]]);
      o.loket = i;
      o.tahap = 'keLoket';
      return;
    }
    const k = this.kursiTerpakai.indexOf(null);
    if (k >= 0 && o.tahap !== 'tunggu') {
      this.kursiTerpakai[k] = o;
      o.kursi = k;
      this.ke(o, [{ x: KURSI[k].x, z: 8.3 }, KURSI[k]]);
      o.tahap = 'tunggu';
      return;
    }
    // Kursi penuh: berdiri menunggu sebentar di tempat.
    o.diamSampai = this.waktu + acak(1.5, 3);
  }

  private pulangkan(o: Orang) {
    if (o.loket !== undefined) { this.loketTerpakai[o.loket] = null; o.loket = undefined; }
    this.beriKantong(o);
    const keKiri = Math.random() < 0.5;
    this.ke(o, [LORONG, PINTU_DALAM, PINTU_LUAR, { x: PINTU_LUAR.x, z: TROTOAR_Z }, { x: keKiri ? DX1 - 1.5 : DX2 + 1.5, z: TROTOAR_Z }]);
    o.tahap = 'pulang';
  }

  /** Apoteker: ambil obat di rak belakang, bawa ke meja, berulang. */
  private aturApoteker(o: Orang) {
    const diMeja = Math.abs(o.grup.position.z - (BELAKANG_MEJA[0].z - DALAM / 2)) < 0.3;
    const sekarang = { x: o.grup.position.x + LEBAR / 2, z: o.grup.position.z + DALAM / 2 };
    if (diMeja) {
      const rak = pilih(RAK_BELAKANG);
      this.ke(o, [{ x: sekarang.x, z: JALUR_APOTEKER_Z }, { x: rak.x, z: JALUR_APOTEKER_Z }, rak]);
      o.hadap = Math.PI;
      o.diamSampai = this.waktu; // diam di rak dihitung saat sampai
    } else {
      const meja = pilih(BELAKANG_MEJA);
      this.ke(o, [{ x: sekarang.x, z: JALUR_APOTEKER_Z }, { x: meja.x, z: JALUR_APOTEKER_Z }, meja]);
      o.hadap = 0;
    }
  }

  private langkahOrang(o: Orang, dt: number) {
    const berhenti = o.diamSampai > this.waktu;
    if (!o.jalur.length && !berhenti) this.putuskan(o);
    const jalan = o.jalur.length > 0 && o.diamSampai <= this.waktu;
    if (jalan) {
      const tujuan = o.jalur[0];
      const arah = tujuan.clone().sub(o.grup.position);
      const jarak = arah.length();
      const langkah = KECEPATAN_ORANG * dt;
      if (jarak > 0.001) o.grup.rotation.y = Math.atan2(arah.x, arah.z);
      if (jarak <= langkah) { o.grup.position.copy(tujuan); o.jalur.shift(); if (!o.jalur.length) this.sampai(o); }
      else o.grup.position.addScaledVector(arah, langkah / jarak);
    } else if (o.hadap !== undefined) {
      o.grup.rotation.y = o.hadap;
    }
    // Muncul dan hilang di ujung trotoar dengan membesar / mengecil.
    const tepi = lewatTepi(o.grup.position.x);
    o.grup.scale.setScalar(tepi > 0 ? Math.max(0.01, 1 - tepi / 1.5) : 1);
    const gaya = jalan ? 'jalan' : o.duduk ? 'duduk' : 'diam';
    if (o.gaya !== gaya) {
      o.aksi[gaya]?.reset().fadeIn(0.3).play();
      if (o.gaya) o.aksi[o.gaya]?.fadeOut(0.3);
      o.gaya = gaya;
    }
    o.campur.update(dt);
  }

  /** Dipanggil sekali saat orang sampai di titik terakhir rutenya. */
  private sampai(o: Orang) {
    switch (o.tahap) {
      case 'lihat': o.diamSampai = this.waktu + acak(3, 6); break;
      case 'tunggu': o.duduk = true; o.hadap = Math.PI; o.diamSampai = this.waktu + acak(2, 4); break;
      case 'keLoket': o.tahap = 'dilayani'; o.hadap = Math.PI; o.diamSampai = this.waktu + acak(3.5, 6); break;
      case 'apoteker': o.diamSampai = this.waktu + acak(1.5, 3); break;
      case 'ojol':
        if (!o.ojolPulang) { o.hadap = Math.PI; o.diamSampai = this.waktu + acak(2.5, 4); }
        break;
    }
  }

  /** Langkah berikutnya setelah sampai dan selesai diam. */
  private putuskan(o: Orang) {
    switch (o.tahap) {
      case 'datang': case 'lihat': this.aturPembeli(o); break;
      case 'tunggu': if (this.loketTerpakai.includes(null)) this.aturPembeli(o); else o.diamSampai = this.waktu + 1; break;
      case 'dilayani': this.pulangkan(o); break;
      case 'pulang': case 'lewat': this.hapusOrang(o); break;
      case 'apoteker': this.aturApoteker(o); break;
      case 'ojol':
        if (!o.ojolPulang) {
          o.ojolPulang = true;
          this.beriKantong(o);
          this.ke(o, [LORONG, PINTU_DALAM, PINTU_LUAR, { x: PARKIR_OJOL.x - 0.2, z: TROTOAR_Z }, { x: PARKIR_OJOL.x - 0.2, z: 12.6 }]);
        } else {
          this.hapusOrang(o);
          if (o.ojol) this.ojolBerangkat(o.ojol);
        }
        break;
    }
  }

  /** Pejalan kaki yang sekadar lewat di trotoar depan atau seberang jalan, tanpa masuk apotek. */
  private datangkanPejalan() {
    if (this.orang.filter((o) => o.tahap === 'lewat').length >= MAKS_LEWAT[this.kualitas]) return;
    const keTimur = Math.random() < 0.5;
    const z = Math.random() < 0.55 ? TROTOAR_Z + acak(-0.5, 0.4) : TROTOAR_SEBERANG_Z + acak(-0.4, 0.4);
    const o = this.buatOrang({ x: keTimur ? DX1 - 1 : DX2 + 1, z }, pilih(WARNA_BAJU));
    this.ke(o, [{ x: keTimur ? DX2 + 1.5 : DX1 - 1.5, z }]);
    o.tahap = 'lewat';
  }

  /** Kantong obat di tangan kanan: tanda pembeli sudah membayar di kasir. */
  private beriKantong(o: Orang) {
    if (o.kantong) return;
    const kantong = new THREE.Group();
    const putih = new THREE.MeshStandardMaterial({ color: 0xffffff, roughness: 0.8 });
    const tosca = new THREE.MeshStandardMaterial({ color: 0x047d78, roughness: 0.6 });
    const badan = new THREE.Mesh(new THREE.BoxGeometry(0.24, 0.28, 0.1), putih);
    const pita = new THREE.Mesh(new THREE.BoxGeometry(0.245, 0.06, 0.105), tosca);
    pita.position.y = 0.06;
    kantong.add(badan, pita);
    kantong.position.set(-0.3, 0.62, 0.02);
    kantong.traverse((x) => { (x as THREE.Mesh).castShadow = this.kualitas === 'penuh'; });
    o.grup.add(kantong);
    o.kantong = kantong;
  }

  private hapusOrang(o: Orang) {
    if (o === this.diikuti) { this.diikuti = null; this.keluarSejak = -1; this.cariDiikutiSetelah = this.waktu + JEDA_ZOOM; }
    this.scene.remove(o.grup);
    this.orang.splice(this.orang.indexOf(o), 1);
  }

  // ------------------------------------------------------------------ ojol
  private buatMotor(dari: Titik, jalur: Titik[], hilangDiUjung: boolean): Ojol | null {
    if (!this.protoIsi || !this.protoKosong) return null;
    return this.buatKendaraan(this.protoIsi, this.protoKosong, dari, jalur, hilangDiUjung);
  }

  /** Kendaraan dari prototipe di model. `kosong` = versi tanpa pengemudi (motor ojol yang sedang parkir). */
  private buatKendaraan(protoIsi: THREE.Object3D, protoKosong: THREE.Object3D | null, dari: Titik, jalur: Titik[], hilangDiUjung: boolean): Ojol {
    // Prototipe membawa transformasi kompresi meshopt: jangan ditimpa, bungkus dalam grup lalu naikkan 50 m.
    const grup = new THREE.Group();
    const isi = protoIsi.clone();
    const kosong = (protoKosong ?? protoIsi).clone();
    for (const b of protoKosong ? [isi, kosong] : [isi]) {
      b.position.y += PROTO_DI_BAWAH_TANAH + TEBAL_ASPAL;
      b.traverse((x) => { const m = x as THREE.Mesh; if (m.isMesh) m.castShadow = this.kualitas === 'penuh'; });
      grup.add(b);
    }
    kosong.visible = false;
    grup.position.copy(ke3d(dari));
    grup.rotation.y = Math.atan2(-(jalur[0].z - dari.z), jalur[0].x - dari.x);
    this.scene.add(grup);
    const o: Ojol = { grup, isi, kosong, jalur: jalur.map((t) => ke3d(t)), skala: 0.01, hilangDiUjung, kecepatan: acak(5.5, 8) };
    this.ojol.push(o);
    return o;
  }

  /** Ojol datang dari kiri, berhenti di petak depan apotek, pengemudinya mengambil pesanan online. */
  private datangkanOjol() {
    if (this.ojolParkir) return;
    const m = this.buatMotor({ x: DX1 - 2, z: LAJUR.timur }, [{ x: PARKIR_OJOL.x, z: LAJUR.timur }, PARKIR_OJOL], false);
    if (!m) return;
    this.ojolParkir = true;
    m.saatSampai = () => {
      m.isi.visible = false;
      m.kosong.visible = true;
      const supir = this.buatOrang({ x: PARKIR_OJOL.x - 0.2, z: 12.6 }, HIJAU_OJOL);
      supir.tahap = 'ojol';
      supir.ojol = m;
      this.ke(supir, [{ x: PARKIR_OJOL.x - 0.2, z: TROTOAR_Z }, PINTU_LUAR, PINTU_DALAM, LORONG, AMBIL_ONLINE]);
      m.saatSampai = undefined;
    };
  }

  private ojolBerangkat(m: Ojol) {
    m.isi.visible = true;
    m.kosong.visible = false;
    m.jalur = [{ x: PARKIR_OJOL.x + 1.5, z: LAJUR.timur }, { x: DX2 + 3, z: LAJUR.timur }].map((t) => ke3d(t));
    m.hilangDiUjung = true;
    m.saatSampai = () => { this.ojolParkir = false; };
  }

  /** Mobil dan motor lain yang hanya lewat di jalan (dua lajur). */
  private kendaraanLewat() {
    if (this.ojol.length >= MAKS_KENDARAAN[this.kualitas]) return;
    const keTimur = Math.random() < 0.5;
    const z = keTimur ? LAJUR.timur : LAJUR.barat;
    // Jangan menumpuk dengan kendaraan lain yang baru muncul di lajur yang sama.
    const ujung = ke3d({ x: keTimur ? DX1 - 3 : DX2 + 3, z });
    if (this.ojol.some((m) => m.grup.position.distanceTo(ujung) < 9)) return;
    const dari = { x: keTimur ? DX1 - 3 : DX2 + 3, z };
    const ke = [{ x: keTimur ? DX2 + 3 : DX1 - 3, z }];
    if (this.protoMobil.length && Math.random() < 0.5) this.buatKendaraan(pilih(this.protoMobil), null, dari, ke, true);
    else this.buatMotor(dari, ke, true);
  }

  private gerakMotor(m: Ojol, dt: number) {
    const tujuan = m.jalur[0];
    if (tujuan) {
      const arah = tujuan.clone().sub(m.grup.position);
      const jarak = arah.length();
      // Model motor menghadap +x; melambat saat mendekati petak parkir.
      if (jarak > 0.05) m.grup.rotation.y = Math.atan2(-arah.z, arah.x);
      const v = m.hilangDiUjung ? m.kecepatan : Math.min(m.kecepatan, 1 + jarak * 1.6);
      if (jarak <= v * dt) {
        m.grup.position.copy(tujuan);
        m.jalur.shift();
        if (!m.jalur.length) m.saatSampai?.();
      } else m.grup.position.addScaledVector(arah, (v * dt) / jarak);
    }
    const tepi = lewatTepi(m.grup.position.x);
    const target = tepi > 0.3 ? Math.max(0.01, 1 - tepi / 2) : 1;
    m.skala += (target - m.skala) * Math.min(1, dt * 8);
    m.grup.scale.setScalar(m.skala);
    if (m.hilangDiUjung && !m.jalur.length) {
      this.scene.remove(m.grup);
      this.ojol.splice(this.ojol.indexOf(m), 1);
    }
  }

  // ------------------------------------------------------------------ pintu geser
  private siapkanPintu(model: THREE.Object3D) {
    model.updateMatrixWorld(true);
    const daun = ['kiri', 'kanan'].map((s) => model.getObjectByName(`pintu_apotek_${s}`)).filter((o): o is THREE.Object3D => !!o);
    if (daun.length !== 2) return;
    const kotak = daun.map((o) => new THREE.Box3().setFromObject(o));
    const pusat = kotak.map((b) => b.getCenter(new THREE.Vector3()));
    const tengah = pusat[0].clone().add(pusat[1]).multiplyScalar(0.5).setY(0);
    daun.forEach((o, i) => {
      const arah = pusat[i].clone().sub(tengah).setY(0);
      const ukuran = kotak[i].getSize(new THREE.Vector3());
      this.pintu.push({ daun: o, dasar: o.position.clone(), geser: arah.normalize().multiplyScalar(ukuran.x * 0.92), tengah, buka: 0 });
    });
  }

  private gerakkanPintu(dt: number) {
    const a = 1 - Math.exp(-dt * 5);
    for (const p of this.pintu) {
      const ada = this.orang.some((o) => o.grup.position.distanceToSquared(p.tengah) < 1.8 * 1.8);
      p.buka += ((ada ? 1 : 0) - p.buka) * a;
      p.daun.position.copy(p.dasar).addScaledVector(p.geser, p.buka);
    }
  }

  // ------------------------------------------------------------------ kamera
  /** Pilih pembeli yang baru datang untuk diikuti, dan tentukan kapan kamera zoom masuk / keluar. */
  private aturDiikuti() {
    if (!this.diikuti && this.waktu >= this.cariDiikutiSetelah) {
      const pintu = ke3d(PINTU_LUAR);
      const calon = this.orang.find((o) => o.tahap === 'datang' && o.grup.position.distanceTo(pintu) < 12);
      if (calon) { calon.diikuti = true; this.diikuti = calon; this.keluarSejak = -1; }
    }
    const o = this.diikuti;
    if (!o) return 0;
    const z = o.grup.position.z + DALAM / 2;                       // posisi denah
    const dekatPintu = o.grup.position.distanceTo(ke3d(PINTU_LUAR)) < 4.5;
    if (o.tahap === 'pulang' && z > PINTU_LUAR.z - 0.2) {
      // Sudah keluar pintu: tahan sebentar, lalu zoom keluar dan lepaskan.
      if (this.keluarSejak < 0) this.keluarSejak = this.waktu;
      if (this.waktu - this.keluarSejak > 1.2) {
        o.diikuti = false;
        this.diikuti = null;
        this.cariDiikutiSetelah = this.waktu + JEDA_ZOOM;
        return 0;
      }
      return 1;
    }
    return z < PINTU_LUAR.z || dekatPintu ? 1 : 0;
  }

  private aturKamera(dt = 0, langsung = false) {
    const mau = this.modelOrang ? this.aturDiikuti() : 0;
    this.zoom += (mau - this.zoom) * (langsung ? 1 : 1 - Math.exp(-dt * 1.3));
    const i = THREE.MathUtils.smoothstep(this.zoom, 0, 1);
    const lerp = THREE.MathUtils.lerp;
    const ayun = Math.sin((this.waktu / KAMERA.periode) * Math.PI * 2) * KAMERA.ayun * (1 - i);
    const az = THREE.MathUtils.degToRad(lerp(KAMERA.azimut, KAMERA_DEKAT.azimut, i) + ayun);
    const el = THREE.MathUtils.degToRad(lerp(KAMERA.tinggi, KAMERA_DEKAT.tinggi, i));
    // Kanvas lebih sempit dari 16:9: mundur supaya isi tetap muat secara mendatar.
    const jarak = lerp(KAMERA.jarak, KAMERA_DEKAT.jarak, i) * Math.max(1, 16 / 9 / this.kamera.aspect) * (this.geserTeks ? 1 : 0.47 + 0.25 * i);
    const p = KAMERA.pandang, q = KAMERA_DEKAT.pandang;
    const t = ke3d({ x: lerp(p.x, q.x, i), z: lerp(p.z, q.z, i) }, lerp(p.y, q.y, i));
    this.kamera.position.set(t.x + Math.sin(az) * Math.cos(el) * jarak, t.y + Math.sin(el) * jarak, t.z + Math.cos(az) * Math.cos(el) * jarak);
    if (this.geserTeks) {
      // Geser sejajar layar ke kiri (isi tampak bergeser ke kanan) sebanding jarak kamera.
      const kanan = new THREE.Vector3().subVectors(t, this.kamera.position).cross(new THREE.Vector3(0, 1, 0)).normalize();
      const geser = kanan.multiplyScalar(-GESER_TEKS * jarak);
      this.kamera.position.add(geser);
      t.add(geser);
    }
    this.kamera.lookAt(t);
  }

  // ------------------------------------------------------------------ loop
  private readonly putar = () => {
    if (!this.aktif) return;
    this.frame = requestAnimationFrame(this.putar);
    const dt = Math.min(this.jam.getDelta(), 0.1);
    this.waktu += dt;
    this.aturKamera(dt);
    if (this.modelOrang) {
      if ((this.tungguPembeli -= dt) <= 0) { this.datangkanPembeli(); this.tungguPembeli = acak(4, 8); }
      if ((this.tungguOjol -= dt) <= 0) { this.datangkanOjol(); this.tungguOjol = acak(22, 32); }
      if ((this.tungguLewat -= dt) <= 0) { this.kendaraanLewat(); this.tungguLewat = acak(1.8, 4); }
      if ((this.tungguPejalan -= dt) <= 0) { this.datangkanPejalan(); this.tungguPejalan = acak(2.5, 5); }
    }
    for (const m of [...this.ojol]) this.gerakMotor(m, dt);
    for (const o of [...this.orang]) this.langkahOrang(o, dt);
    this.gerakkanPintu(dt);
    // Tanda tambah hijau berdenyut pelan seperti papan apotek yang menyala.
    for (const b of this.led) b.emissiveIntensity = 2.2 + Math.sin(this.waktu * 2.4) * 1.2;
    this.renderer.render(this.scene, this.kamera);
  };

  private ukurUlang() {
    const { clientWidth: w, clientHeight: h } = this.canvas;
    if (!w || !h) return;
    this.renderer.setSize(w, h, false);
    this.kamera.aspect = w / h;
    this.kamera.updateProjectionMatrix();
    this.aturKamera();
    if (!this.aktif) this.renderer.render(this.scene, this.kamera);
  }

  private readonly kontekHilang = (e: Event) => {
    e.preventDefault();
    this.setAktif(false);
    this.saatGagal();
  };
}
