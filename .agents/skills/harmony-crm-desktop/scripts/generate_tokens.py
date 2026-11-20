#!/usr/bin/env python3
"""Generate deterministic CSS/Avalonia resources from CRM semantic tokens."""
import argparse
import json
from pathlib import Path
from xml.sax.saxutils import escape


def luminance(color):
    channels = [int(color[i:i + 2], 16) / 255 for i in (1, 3, 5)]
    channels = [v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4 for v in channels]
    return sum(a * b for a, b in zip(channels, (0.2126, 0.7152, 0.0722)))


def contrast(a, b):
    high, low = sorted((luminance(a), luminance(b)), reverse=True)
    return (high + 0.05) / (low + 0.05)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--tokens', type=Path, required=True)
    parser.add_argument('--out', type=Path, required=True)
    args = parser.parse_args()
    data = json.loads(args.tokens.read_text(encoding='utf-8'))
    args.out.mkdir(parents=True, exist_ok=True)
    resolved = {}
    failures = []
    pairs = [('Text', 'Canvas'), ('Muted', 'Canvas'), ('OnPrimary', 'Primary'), ('OnSidebar', 'Sidebar'), ('Success', 'SuccessSurface'), ('Error', 'ErrorSurface'), ('Warning', 'WarningSurface'), ('Info', 'InfoSurface')]
    for theme in ('light', 'dark'):
        resolved[theme] = {key: data['primitives'][alias] for key, alias in data[theme].items()}
        for foreground, background in pairs:
            ratio = contrast(resolved[theme][foreground], resolved[theme][background])
            print(f'{theme}: {foreground}/{background} {ratio:.2f}:1')
            if ratio < 4.5:
                failures.append(f'{theme}:{foreground}/{background}')
    if failures:
        raise SystemExit('AA contrast failed: ' + ', '.join(failures))
    css = ['/* Generated from tokens.json; edit the source, not this file. */']
    for theme in ('light', 'dark'):
        css.append(':root {' if theme == 'light' else ':root[data-theme="dark"] {')
        css.extend(f'  --color-{key.lower()}: {value};' for key, value in resolved[theme].items())
        if theme == 'light':
            for group, values in (("space", data['spacing']), ("radius", data['radius']), ("font-size", data['fontSizes'])):
                css.extend(f'  --{group}-{key.lower()}: {value}px;' for key, value in values.items())
        css.append('}')
    (args.out / 'theme.css').write_text('\n'.join(css) + '\n', encoding='utf-8')
    axaml = ['<!-- Generated from tokens.json; edit the source. -->', '<ResourceDictionary xmlns="https://github.com/avaloniaui" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">', '  <ResourceDictionary.ThemeDictionaries>']
    for theme in ('light', 'dark'):
        axaml.append(f'    <ResourceDictionary x:Key="{theme.title()}">')
        axaml.extend(f'      <SolidColorBrush x:Key="{escape(key)}Brush" Color="{value}" />' for key, value in resolved[theme].items())
        axaml.append('    </ResourceDictionary>')
    axaml.extend(['  </ResourceDictionary.ThemeDictionaries>', '</ResourceDictionary>'])
    (args.out / 'Theme.axaml').write_text('\n'.join(axaml) + '\n', encoding='utf-8')
    print('Generated theme.css and Theme.axaml successfully.')


if __name__ == '__main__':
    main()
