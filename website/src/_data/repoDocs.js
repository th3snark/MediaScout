const fs = require("fs");
const path = require("path");
const MarkdownIt = require("markdown-it");

const md = new MarkdownIt({ html: false, linkify: true });

// Gives every heading the id GitHub gives it (lower case, punctuation dropped, each space a hyphen), so the "#section" links
// the Markdown files make to their own headings work on the site as they do on GitHub.
function headingId(text) {
  return text.toLowerCase().replace(/[^\p{L}\p{N}\s_-]/gu, "").replace(/\s/g, "-");
}

md.core.ruler.push("heading_ids", (state) => {
  const used = new Map();
  state.tokens.forEach((token, i) => {
    if (token.type !== "heading_open") return;
    const base = headingId(state.tokens[i + 1].content);
    const count = used.get(base) || 0;
    used.set(base, count + 1);
    token.attrSet("id", count ? `${base}-${count}` : base);
  });
});

const REPO_ROOT = path.join(__dirname, "..", "..", "..");
const README_PATH = path.join(REPO_ROOT, "README.md");
const RELEASE_NOTES_PATH = path.join(REPO_ROOT, "RELEASE_NOTES.md");
const ORIGINS_PATH = path.join(REPO_ROOT, "ORIGINS.md");
const NOTICES_PATH = path.join(REPO_ROOT, "THIRD-PARTY-NOTICES.md");

// Stable heading README.md is split on: everything before it is the
// short intro/feature pitch (used on Home), everything from it onward
// is the metadata-format deep dive (used on How It Works).
const SPLIT_HEADING = "## Metadata files MediaScout writes";

function splitReadme(source) {
  const index = source.indexOf(SPLIT_HEADING);
  if (index === -1) {
    return { intro: source, deepDive: "" };
  }
  return {
    intro: source.slice(0, index),
    deepDive: source.slice(index),
  };
}

// RELEASE_NOTES.md cross-links back to README.md as a relative repo file;
// on the site that content lives at /how-it-works/ instead.
function rewriteRepoLinks(source) {
  return source
    .replace(/\]\(README\.md\)/g, "](/how-it-works/)")
    .replace(/\]\(LICENSE\)/g, "](/license/)")
    .replace(/\]\(ORIGINS\.md\)/g, "](/origins/)")
    .replace(/\]\(RELEASE_NOTES\.md\)/g, "](/whats-new/)")
    .replace(/\]\(THIRD-PARTY-NOTICES\.md\)/g, "](/third-party-notices/)");
}

// A file saved with a byte-order mark would otherwise start its first line with an
// invisible character, and markdown-it then shows "# Title" as plain text instead of
// a heading.
function readDoc(filePath) {
  return fs.readFileSync(filePath, "utf8").replace(/^﻿/, "");
}

module.exports = function () {
  const readmeSource = rewriteRepoLinks(readDoc(README_PATH));
  const releaseNotesSource = rewriteRepoLinks(readDoc(RELEASE_NOTES_PATH));
  const originsSource = rewriteRepoLinks(readDoc(ORIGINS_PATH));
  const { intro, deepDive } = splitReadme(readmeSource);

  return {
    readmeIntroHtml: md.render(intro),
    readmeDeepDiveHtml: md.render(deepDive),
    releaseNotesHtml: md.render(releaseNotesSource),
    originsHtml: md.render(originsSource),
    noticesHtml: md.render(rewriteRepoLinks(readDoc(NOTICES_PATH))),
  };
};
