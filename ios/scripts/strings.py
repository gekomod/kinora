"""Przenosi teksty z Androida do Localizable.strings. Uruchom po zmianie tekstów: python ios/scripts/strings.py"""
import pathlib, re, xml.etree.ElementTree as ET
root = pathlib.Path(__file__).resolve().parents[2]
extra = {  # tylko iPhone i iPad
    'pl': {'local_network': 'Jeśli serwer jest w domu, sprawdź też Ustawienia → Prywatność → Sieć lokalna → Kinora.', 'remove': 'Usuń', 'quick_off': 'Logowanie kodem jest wyłączone na tym serwerze', 'quick_expired': 'Kod wygasł. Spróbuj jeszcze raz.'},
    'en': {'local_network': 'If the server is at home, also check Settings → Privacy → Local Network → Kinora.', 'remove': 'Remove', 'quick_off': 'Signing in with a code is turned off on this server', 'quick_expired': 'The code has expired. Try again.'},
    'de': {'local_network': 'Steht der Server zu Hause, prüfe auch Einstellungen → Datenschutz → Lokales Netzwerk → Kinora.', 'remove': 'Entfernen', 'quick_off': 'Die Anmeldung mit Code ist auf diesem Server deaktiviert', 'quick_expired': 'Der Code ist abgelaufen. Versuche es noch einmal.'},
}
privacy = {'pl': 'Kinora łączy się z Twoim serwerem filmów w domowej sieci.', 'en': 'Kinora connects to your media server on your home network.', 'de': 'Kinora verbindet sich mit deinem Medienserver im Heimnetz.'}
quote = lambda s: s.replace('\\', '\\\\').replace('"', '\\"').replace('\n', '\\n')
keys = {}
for lang, folder in {'en': 'values', 'pl': 'values-pl', 'de': 'values-de'}.items():
    texts = {}
    for e in ET.parse(root / 'app/src/main/res' / folder / 'strings.xml').getroot().iter('string'):
        t = ''.join(e.itertext()).strip().strip('"')
        t = t.replace("\\'", "'").replace('\\"', '"').replace('\\n', '\n').replace('\\u0020', ' ')
        texts[e.get('name')] = re.sub(r'%(\d\$)?s', lambda m: f"%{m.group(1) or ''}@", t)
    texts.update(extra[lang]); keys[lang] = set(texts)
    out = root / 'ios/Kinora' / f'{lang}.lproj'; out.mkdir(parents=True, exist_ok=True)
    (out / 'Localizable.strings').write_text(''.join(f'"{k}" = "{quote(v)}";\n' for k, v in sorted(texts.items())), encoding='utf-8', newline='\n')
    (out / 'InfoPlist.strings').write_text(f'"NSLocalNetworkUsageDescription" = "{privacy[lang]}";\n', encoding='utf-8', newline='\n')
for lang in ('pl', 'de'):
    print(lang, 'brakuje:', sorted(keys['en'] - keys[lang]), 'ponad angielski:', sorted(keys[lang] - keys['en']))
