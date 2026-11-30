import fs from 'node:fs/promises';

const manifestPath = process.argv[2];
if (!manifestPath) {
  throw new Error('Informe o caminho do AndroidManifest.xml.');
}

let manifest = await fs.readFile(manifestPath, 'utf8');

if (!manifest.includes('android.permission.INTERNET')) {
  manifest = manifest.replace(
    /(<manifest\\b[^>]*>)/,
    '$1\\n    <uses-permission android:name="android.permission.INTERNET" />'
  );
}

if (!manifest.includes('android:usesCleartextTraffic=')) {
  manifest = manifest.replace(
    /<application\\b/,
    '<application android:usesCleartextTraffic="true"'
  );
}

await fs.writeFile(manifestPath, manifest, 'utf8');
console.log('AndroidManifest configurado para API na rede local.');
