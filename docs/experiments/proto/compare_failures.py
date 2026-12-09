"""CorpusTests の失敗の集合と corpus_scan.py の失敗の集合を、実体のパスで突き合わせる。

使い方: python -I compare_failures.py <corpus-report.failures.tsv> <corpus_scan の出力.json.pkl> [...]
corpus_scan.py はシンボリックリンクをたどらないので、リンク先は別に走らせた .pkl を並べて渡す。
"""
import os
import pickle
import sys

FORMATS = ('.tex', '.mate', '.model', '.menu')


def key(path):
    return os.path.normcase(os.path.realpath(path))


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    tsv, pkls = sys.argv[1], sys.argv[2:]
    csharp = {}
    with open(tsv, encoding='utf-8') as fp:
        for line in fp:
            path, ext, reason = line.rstrip('\n').split('\t', 2)
            if ext in FORMATS:
                csharp[key(path)] = (path, reason)
    reference = {}
    scanned = set()
    for pkl in pkls:
        with open(pkl, 'rb') as fp:
            for path, ext, _, err in pickle.load(fp):
                scanned.add(key(path))
                if err:
                    reference[key(path)] = (path, err)

    only_csharp = sorted(set(csharp) - set(reference))
    only_reference = sorted(set(reference) - set(csharp))
    print('C# の失敗: %d、参照の失敗: %d、共通: %d' % (len(csharp), len(reference), len(set(csharp) & set(reference))))
    print('\n## C# だけが失敗 (%d)' % len(only_csharp))
    for k in only_csharp:
        note = '' if k in scanned else ' [参照側が走査していない]'
        print('- %s: %s%s' % (csharp[k][0], csharp[k][1], note))
    print('\n## 参照だけが失敗 (%d)' % len(only_reference))
    for k in only_reference:
        print('- %s: %s' % reference[k])


if __name__ == '__main__':
    main()
