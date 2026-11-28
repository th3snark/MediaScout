const DOWNLOADS = "https://downloads.mediascout.e2e4.co.uk";
const FEED_URL = `${DOWNLOADS}/releases.win.json`;
const CHECKSUMS_URL = `${DOWNLOADS}/checksums.sha256`;
const SETUP_FILE = "MediaScout-win-Setup.exe";
const PORTABLE_FILE = "MediaScout-win-Portable.zip";

// Every reply from this Worker is JSON, so the browser must never guess another type.
const JSON_HEADERS = { "X-Content-Type-Options": "nosniff" };

function json(body, status = 200) {
  return Response.json(body, { status, headers: JSON_HEADERS });
}

function compareVersions(a, b) {
  const partsA = a.split(".").map(Number);
  const partsB = b.split(".").map(Number);
  const length = Math.max(partsA.length, partsB.length);

  for (let i = 0; i < length; i++) {
    const diff = (partsA[i] ?? 0) - (partsB[i] ?? 0);
    if (diff !== 0) return diff;
  }

  return 0;
}

// checksums.sha256 is written by the release workflow ("<hash>  <file name>" per line) for the two files
// people download by hand. It is missing until the first release that publishes it, which is fine:
// the download page then shows no checksums rather than a wrong one.
async function fetchChecksums() {
  try {
    const response = await fetch(CHECKSUMS_URL, {
      cf: { cacheTtl: 60, cacheEverything: true },
    });
    if (!response.ok) return {};

    const checksums = {};
    for (const line of (await response.text()).split("\n")) {
      const match = /^([0-9a-fA-F]{64})\s+\*?(\S+)\s*$/.exec(line.trim());
      if (match) checksums[match[2]] = match[1].toLowerCase();
    }
    return checksums;
  } catch {
    return {};
  }
}

// The size shown next to the download button is the installer's, not the update package's.
async function fetchSetupSize() {
  try {
    const response = await fetch(`${DOWNLOADS}/${SETUP_FILE}`, {
      method: "HEAD",
      cf: { cacheTtl: 60, cacheEverything: true },
    });
    const length = Number(response.headers.get("content-length"));
    return response.ok && Number.isFinite(length) && length > 0 ? length : undefined;
  } catch {
    return undefined;
  }
}

async function handleLatest() {
  try {
    const feedResponse = await fetch(FEED_URL, {
      cf: { cacheTtl: 60, cacheEverything: true },
    });

    if (!feedResponse.ok) {
      return json({ error: "feed unavailable" }, 502);
    }

    const feed = await feedResponse.json();
    const assets = Array.isArray(feed.Assets) ? feed.Assets : [];
    const fullReleases = assets.filter((asset) => asset.Type === "Full");

    if (fullReleases.length === 0) {
      return json({ error: "no releases found" }, 404);
    }

    const latest = fullReleases.reduce((newest, candidate) =>
      compareVersions(candidate.Version, newest.Version) > 0 ? candidate : newest
    );

    const [checksums, setupSizeBytes] = await Promise.all([fetchChecksums(), fetchSetupSize()]);

    return json({
      version: latest.Version,
      setupSizeBytes,
      setupSha256: checksums[SETUP_FILE],
      portableSha256: checksums[PORTABLE_FILE],
      setupUrl: `${DOWNLOADS}/${SETUP_FILE}`,
      portableUrl: `${DOWNLOADS}/${PORTABLE_FILE}`,
    });
  } catch {
    return json({ error: "lookup failed" }, 502);
  }
}

export default {
  async fetch(request, env) {
    const url = new URL(request.url);
    if (url.pathname === "/api/latest") {
      return handleLatest();
    }
    // Static assets are served ahead of the Worker by default for any path
    // that matches a built file; this only runs for paths that don't.
    return env.ASSETS.fetch(request);
  },
};
