// Fills in the current version, installer size and checksums on the download page from the Worker's
// /api/latest. The values are written as plain text, never as HTML. The checksum block stays hidden
// until the release workflow has published checksums.sha256, so it never shows a wrong value.
fetch("/api/latest")
  .then((response) => response.json())
  .then((data) => {
    const versionEl = document.getElementById("download-version");
    if (data.version) {
      const size = data.setupSizeBytes
        ? ` · ${(data.setupSizeBytes / (1024 * 1024)).toFixed(1)} MB`
        : "";
      versionEl.textContent = `Current version: ${data.version}${size}`;
    }
    if (data.setupSha256 && data.portableSha256) {
      document.getElementById("download-sha256-setup").textContent = data.setupSha256;
      document.getElementById("download-sha256-portable").textContent = data.portableSha256;
      document.getElementById("verify-download").hidden = false;
    }
  })
  .catch(() => {
    // Download buttons work regardless; this is just supplementary info.
  });
