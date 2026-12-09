"""COM3D2 Mod コーパスの形式分布とストリーム終端一致を集計する（プロトタイプ用の使い捨て）。"""
import os, sys, struct, json, collections, time
from multiprocessing import Pool

ROOT = sys.argv[1] if len(sys.argv) > 1 else r"W:\COM3D2_5\Mod"
OUT = sys.argv[2] if len(sys.argv) > 2 else "corpus_scan.json"


class R:
    def __init__(self, b):
        self.b = b; self.p = 0
    def u8(self):
        v = self.b[self.p]; self.p += 1; return v
    def i32(self):
        v = struct.unpack_from('<i', self.b, self.p)[0]; self.p += 4; return v
    def u16(self):
        v = struct.unpack_from('<H', self.b, self.p)[0]; self.p += 2; return v
    def f(self):
        v = struct.unpack_from('<f', self.b, self.p)[0]; self.p += 4; return v
    def skip(self, n):
        self.p += n
        if self.p > len(self.b): raise EOFError("skip past end")
    def bool(self): return self.u8() != 0
    def s(self):
        n = 0; shift = 0
        while True:
            c = self.u8(); n |= (c & 0x7f) << shift; shift += 7
            if not c & 0x80: break
        v = self.b[self.p:self.p + n]
        if len(v) != n: raise EOFError("string past end")
        self.p += n
        return v.decode('utf-8', 'replace')


def read_material(r, info):
    name = r.s(); shader = r.s(); defmat = r.s()
    info['shaders'].append(shader); info['defmats'].append(defmat)
    if name.startswith('gp03_'):
        if r.bool(): r.f()
    while True:
        t = r.s()
        if t == 'end': break
        prop = r.s()
        info['props'].append(t + ':' + prop)
        if t == 'tex':
            sub = r.s()
            info['props'].append('texsub:' + sub)
            if sub == 'tex2d':
                tn = r.s(); r.s(); r.skip(16)
                info['texrefs'].append(tn)
            elif sub == 'texRT':
                r.s(); r.s()
        elif t in ('col', 'vec'): r.skip(16)
        elif t in ('f', 'range'): r.skip(4)
        elif t in ('tex_offset', 'tex_scale'): r.skip(8)
        elif t == 'keyword':
            n = r.i32()
            for _ in range(n): info['keywords'].append(r.s()); r.bool()
        else:
            raise ValueError('bad prop type ' + t)


def scan_model(b, fname):
    info = collections.defaultdict(list)
    r = R(b)
    if r.s() != 'CM3D2_MESH': raise ValueError('header')
    ver = r.i32(); info['ver'] = ver
    r.s(); root = r.s(); nb = r.i32()
    if 2104 <= ver < 2200: info['shadowmode'] = r.s()
    names = []
    for _ in range(nb): names.append(r.s()); r.u8()
    if root not in names: info['flags'].append('root_missing')
    for _ in range(nb):
        pi = r.i32()
        if pi >= nb: info['flags'].append('parent_oob')
    for _ in range(nb):
        r.skip(28)
        if ver >= 2001 and r.bool(): r.skip(12)
    nv = r.i32(); nsub = r.i32(); nref = r.i32()
    info['nv'] = nv; info['nsub'] = nsub; info['nref'] = nref
    refs = [r.s() for _ in range(nref)]
    missing_ref = sum(1 for x in refs if x not in names)
    if missing_ref: info['flags'].append('boneref_missing')
    r.skip(64 * nref)
    uvf = [False] * 7
    if ver >= 2101: uvf = [r.bool() for _ in range(7)]
    info['uvflags'] = ''.join('1' if x else '0' for x in uvf)
    stride = 32 + 8 * sum(uvf)
    r.skip(stride * nv)
    nt = r.i32(); info['ntan'] = nt
    if nt not in (0, nv): info['flags'].append('tan_count_mismatch')
    r.skip(16 * nt)
    bad_idx = 0; bad_w = 0
    for _ in range(nv):
        idx = struct.unpack_from('<4H', b, r.p); r.p += 8
        w = struct.unpack_from('<4f', b, r.p); r.p += 16
        if any(i >= nref for i in idx): bad_idx += 1
        s = sum(w)
        if not (0.98 <= s <= 1.02) or any(x < -1e-4 for x in w): bad_w += 1
    if bad_idx: info['flags'].append('weight_idx_oob'); info['bad_idx'] = bad_idx
    if bad_w: info['flags'].append('weight_sum_off'); info['bad_w'] = bad_w
    tri_oob = 0; tri_mod3 = 0
    for _ in range(nsub):
        n = r.i32()
        tris = struct.unpack_from('<%dH' % n, b, r.p); r.p += 2 * n
        if n % 3: tri_mod3 += 1
        if tris and max(tris) >= nv: tri_oob += 1
    if tri_oob: info['flags'].append('tri_idx_oob')
    if tri_mod3: info['flags'].append('tri_not_mod3')
    nm = r.i32(); info['nmat'] = nm
    for _ in range(nm): read_material(r, info)
    nmorph = 0
    while True:
        t = r.s()
        if t == 'end': break
        if t != 'morph': raise ValueError('bad block ' + t)
        nmorph += 1
        r.s(); n = r.i32(); hastan = False
        if ver >= 2102: hastan = r.bool()
        r.skip(n * (2 + 24 + (16 if hastan else 0)))
    info['nmorph'] = nmorph
    if ver >= 2100:
        if r.i32() != 0:
            info['skinthick'] = 1
            if r.s() != 'SkinThickness': raise ValueError('skinthick header')
            r.i32(); r.bool(); ng = r.i32()
            for _ in range(ng):
                r.s(); r.s(); r.s(); r.s(); r.i32(); npt = r.i32()
                for _ in range(npt):
                    r.s(); r.f(); nd = r.i32(); r.skip(12 * nd)
    info['tail'] = len(b) - r.p
    return info


def scan_mate(b, fname):
    info = collections.defaultdict(list)
    r = R(b)
    if r.s() != 'CM3D2_MATERIAL': raise ValueError('header')
    info['ver'] = r.i32(); r.s()
    read_material(r, info)
    info['tail'] = len(b) - r.p
    return info


DXT_BLOCK = {10: 8, 12: 16}


def dxt_size(w, h, fmt, mips):
    total = 0
    while True:
        total += max(1, (w + 3) // 4) * max(1, (h + 3) // 4) * DXT_BLOCK[fmt]
        if not mips or (w == 1 and h == 1): break
        w = max(1, w // 2); h = max(1, h // 2)
    return total


def scan_tex(path, size):
    info = {}
    with open(path, 'rb') as fp:
        b = fp.read(4096)
    r = R(b)
    if r.s() != 'CM3D2_TEX': raise ValueError('header')
    ver = r.i32(); info['ver'] = ver; r.s()
    w = h = 0; fmt = 5
    if ver >= 1010:
        if ver >= 1011:
            n = r.i32(); info['rects'] = n; r.skip(16 * n)
        w = r.i32(); h = r.i32(); fmt = r.i32()
    dl = r.i32()
    info['fmt'] = fmt
    info['tail'] = size - (r.p + dl)
    head = b[r.p:r.p + 8]
    if fmt in (5, 3):
        info['payload'] = 'png' if head.startswith(b'\x89PNG') else ('jpg' if head[:2] == b'\xff\xd8' else 'other')
    if fmt in DXT_BLOCK and w and h:
        if dl == dxt_size(w, h, fmt, False): info['mips'] = 'none'
        elif dl == dxt_size(w, h, fmt, True): info['mips'] = 'full'
        else: info['mips'] = 'other'
        info['pow2'] = (w & (w - 1)) == 0 and (h & (h - 1)) == 0
        info['mul4'] = w % 4 == 0 and h % 4 == 0
    return info


def scan_menu(b, fname):
    info = collections.defaultdict(list)
    r = R(b)
    if r.s() != 'CM3D2_MENU': raise ValueError('header')
    info['ver'] = r.i32(); r.s(); r.s(); r.s(); r.s(); body = r.i32()
    start = r.p
    additem = 0
    while True:
        n = r.u8()
        if n == 0: break
        args = [r.s() for _ in range(n)]
        cmd = args[0].lower() if args else ''
        info['cmds'].append(cmd)
        if cmd == 'additem': additem += 1
        if cmd == 'end': break
    info['additem'] = additem
    info['body_match'] = (r.p - start) == body
    info['tail'] = len(b) - r.p
    return info


def work(item):
    path, ext = item
    try:
        size = os.path.getsize(path)
        if ext == '.tex':
            return path, ext, scan_tex(path, size), None
        with open(path, 'rb') as fp:
            b = fp.read()
        fn = {'.model': scan_model, '.mate': scan_mate, '.menu': scan_menu}[ext]
        return path, ext, dict(fn(b, path)), None
    except Exception as e:
        return path, ext, None, '%s: %s' % (type(e).__name__, e)


def main():
    t0 = time.time()
    items = []
    for dp, dn, fns in os.walk(ROOT):
        for f in fns:
            ext = os.path.splitext(f)[1].lower()
            if ext in ('.model', '.mate', '.tex', '.menu'):
                items.append((os.path.join(dp, f), ext))
    t_walk = time.time() - t0
    res = []
    with Pool(12) as pool:
        for x in pool.imap_unordered(work, items, chunksize=64):
            res.append(x)
    t_all = time.time() - t0
    import pickle
    pickle.dump(res, open(OUT + '.pkl', 'wb'))

    C = collections.Counter
    out = {'walk_sec': round(t_walk, 1), 'total_sec': round(t_all, 1), 'files': C(e for _, e in items)}
    errs = [(p, e) for p, _, _, e in res if e]
    out['errors'] = len(errs); out['error_samples'] = errs[:30]
    out['error_kinds'] = C(e.split(':')[0] + ':' + e.split(':', 1)[1][:40] for _, e in errs).most_common(15)
    by = collections.defaultdict(list)
    for p, e, i, err in res:
        if i is not None: by[e].append((p, i))
    tx = by['.tex']
    out['tex_ver'] = C(i['ver'] for _, i in tx)
    out['tex_fmt'] = C(i['fmt'] for _, i in tx)
    out['tex_tail_nonzero'] = sum(1 for _, i in tx if i['tail'] != 0)
    out['tex_tail_samples'] = [(p, i['tail']) for p, i in tx if i['tail'] != 0][:10]
    out['tex_payload'] = C(i.get('payload') for _, i in tx if 'payload' in i)
    out['tex_mips'] = C((i['fmt'], i.get('mips')) for _, i in tx if 'mips' in i)
    out['tex_dxt_nonmul4'] = sum(1 for _, i in tx if 'mul4' in i and not i['mul4'])
    out['tex_rects'] = sum(1 for _, i in tx if i.get('rects'))
    mt = by['.mate']
    out['mate_ver'] = C(i['ver'] for _, i in mt)
    out['mate_tail_nonzero'] = sum(1 for _, i in mt if i['tail'] != 0)
    md = by['.model']
    out['model_ver'] = C(i['ver'] for _, i in md)
    out['model_tail_nonzero'] = sum(1 for _, i in md if i['tail'] != 0)
    out['model_tail_samples'] = [(p, i['tail']) for p, i in md if i['tail'] != 0][:10]
    out['model_flags'] = C(fl for _, i in md for fl in i.get('flags', []))
    out['model_flag_samples'] = collections.defaultdict(list)
    for p, i in md:
        for fl in i.get('flags', []):
            if len(out['model_flag_samples'][fl]) < 5: out['model_flag_samples'][fl].append(p)
    out['model_nv_gt_65535'] = sum(1 for _, i in md if i['nv'] > 65535)
    out['model_nv_max'] = max((i['nv'] for _, i in md), default=0)
    out['model_uvflags'] = C(i.get('uvflags') for _, i in md)
    out['model_morph'] = sum(1 for _, i in md if i['nmorph'])
    out['model_skinthick'] = sum(1 for _, i in md if i.get('skinthick'))
    out['model_shadowmode'] = C(i.get('shadowmode') for _, i in md if 'shadowmode' in i)
    allmat = mt + md
    out['shaders'] = C(s for _, i in allmat for s in i.get('shaders', [])).most_common(60)
    out['shaders_in_mate'] = C(s for _, i in mt for s in i.get('shaders', [])).most_common(60)
    out['defmats'] = C(s for _, i in allmat for s in i.get('defmats', [])).most_common(40)
    out['props'] = C(s for _, i in allmat for s in i.get('props', [])).most_common(120)
    out['keywords'] = C(s for _, i in allmat for s in i.get('keywords', [])).most_common(40)
    mn = by['.menu']
    out['menu_ver'] = C(i['ver'] for _, i in mn)
    out['menu_body_mismatch'] = sum(1 for _, i in mn if not i['body_match'])
    out['menu_tail_nonzero'] = sum(1 for _, i in mn if i['tail'] != 0)
    out['menu_cmds'] = C(c for _, i in mn for c in set(i.get('cmds', []))).most_common(80)
    out['menu_additem'] = C(min(i['additem'], 3) for _, i in mn)

    # フラット名の衝突
    names = collections.defaultdict(list)
    for p, e in items:
        names[os.path.basename(p).lower()].append(p)
    coll = {k: v for k, v in names.items() if len(v) > 1}
    out['flat_names'] = len(names)
    out['flat_collisions'] = len(coll)
    out['flat_collisions_by_ext'] = C(os.path.splitext(k)[1] for k in coll)
    diff_size = 0
    for k, v in coll.items():
        if len(set(os.path.getsize(x) for x in v)) > 1: diff_size += 1
    out['flat_collisions_diff_size'] = diff_size
    out['flat_collision_samples'] = [(k, v[:3]) for k, v in list(coll.items())[:8]]
    # 大文字小文字だけ違う参照の数
    case_only = collections.defaultdict(set)
    for p, e in items:
        case_only[os.path.basename(p).lower()].add(os.path.basename(p))
    out['case_variants'] = sum(1 for v in case_only.values() if len(v) > 1)
    # .mate/.model から参照される .tex の解決率
    texset = set(k for k in names if k.endswith('.tex'))
    refs = C((t + '.tex').lower() for _, i in allmat for t in i.get('texrefs', []))
    out['texref_unique'] = len(refs)
    out['texref_unresolved'] = sum(1 for t in refs if t not in texset)
    out['texref_unresolved_samples'] = [t for t in refs if t not in texset][:15]

    with open(OUT, 'w', encoding='utf-8') as fp:
        json.dump(out, fp, ensure_ascii=False, indent=1, default=list)
    print('done', t_all)


if __name__ == '__main__':
    main()
