"""Keep CHANGELOG.md short enough for Thunderstore (100,000 characters; we aim for under 40,000).

CHANGELOG.md keeps the newest KEEP versions ("## x.y.z" sections); older sections move to the top of
docs/CHANGELOG-archive.md (newest first), which is never packaged. Run it before a release:

    python tools/trim_changelog.py            # keep 10 versions
    python tools/trim_changelog.py --keep 8

The Package target and ThunderstoreLimitsTests fail when CHANGELOG.md is over the limit.
"""
import argparse
import os
import re

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
CHANGELOG = os.path.join(ROOT, 'CHANGELOG.md')
ARCHIVE = os.path.join(ROOT, 'docs', 'CHANGELOG-archive.md')
POINTER = 'Older versions: docs/CHANGELOG-archive.md in the GitHub repository.'
ARCHIVE_HEAD = '# Changelog archive\n\nThe versions trimmed from CHANGELOG.md (Thunderstore\'s 100,000 character limit), newest first.\n'


def split(text):
    """(head, [sections]) where each section starts with '## '."""
    parts = re.split(r'(?m)^(?=## )', text)
    return parts[0], parts[1:]


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--keep', type=int, default=10)
    keep = ap.parse_args().keep

    text = open(CHANGELOG, encoding='utf-8').read().replace('\r\n', '\n')
    head, sections = split(text)
    head = head.replace(POINTER + '\n\n', '').replace(POINTER + '\n', '')
    if len(sections) <= keep:
        print(f'CHANGELOG.md: {len(sections)} versions, {len(text)} characters; nothing to move.')
        return
    kept, old = sections[:keep], sections[keep:]

    if os.path.exists(ARCHIVE):
        ahead, asections = split(open(ARCHIVE, encoding='utf-8').read().replace('\r\n', '\n'))
    else:
        ahead, asections = ARCHIVE_HEAD + '\n', []
    known = {s.split('\n', 1)[0] for s in asections}
    moved = [s for s in old if s.split('\n', 1)[0] not in known]
    body = ''.join(s if s.endswith('\n\n') else s.rstrip('\n') + '\n\n' for s in moved + asections)
    os.makedirs(os.path.dirname(ARCHIVE), exist_ok=True)
    open(ARCHIVE, 'w', encoding='utf-8', newline='\n').write(ahead + body.rstrip('\n') + '\n')

    out = head.rstrip('\n') + '\n\n' + ''.join(kept).rstrip('\n') + '\n\n' + POINTER + '\n'
    open(CHANGELOG, 'w', encoding='utf-8', newline='\n').write(out)
    print(f'CHANGELOG.md: kept {len(kept)} versions ({len(out)} characters); moved {len(moved)} to docs/CHANGELOG-archive.md.')


if __name__ == '__main__':
    main()
