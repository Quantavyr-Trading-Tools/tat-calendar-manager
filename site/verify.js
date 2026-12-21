// Compare locally with the companion file. Never run or transmit the installer.
(() => {
  if (!window.crypto?.subtle || !File.prototype.arrayBuffer || !File.prototype.text) return;
  const setup = document.getElementById('setup-file');
  const checksum = document.getElementById('checksum-file');
  const result = document.getElementById('result');
  const name = document.getElementById('setup-download').pathname.split('/').pop();
  let revision = 0;

  async function check() {
    const current = ++revision;
    const show = (state, message) => {
      if (current !== revision) return;
      result.dataset.state = state;
      result.textContent = message;
    };
    const file = setup.files[0];
    const reference = checksum.files[0];
    if (!file || !reference) return show('waiting', 'Select both files to check them.');
    if (file.name !== name || reference.name !== name + '.sha256' ||
        !file.size || file.size > 32 * 1024 * 1024 || reference.size > 512) {
      return show('error', 'Stop. Choose the original installer and its .exe.sha256 file. Check for renamed copies in Downloads.');
    }
    show('waiting', 'Checking the installer on this device…');
    try {
      const expected = (await reference.text()).trim().split(/\s+/);
      if (expected.length !== 2 || expected[1] !== name || !/^[a-f0-9]{64}$/i.test(expected[0])) {
        return show('error', 'Stop. The verification file is not valid for this installer.');
      }
      const digest = await crypto.subtle.digest('SHA-256', await file.arrayBuffer());
      const actual = Array.from(new Uint8Array(digest), b => b.toString(16).padStart(2, '0')).join('');
      if (actual !== expected[0].toLowerCase()) {
        return show('error', 'Files do not match. Do not run this installer. Download both files again from the official release.');
      }
      show('match', 'Files match. Continue to step 3 only if both files came from the official release.');
    } catch {
      show('error', 'The check could not finish. Leave the installer closed and use the installation guide.');
    }
  }

  setup.addEventListener('change', check);
  checksum.addEventListener('change', check);
  document.getElementById('fallback').hidden = true;
  document.getElementById('checker').hidden = false;
})();
