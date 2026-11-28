const fs = require("fs");
const path = require("path");

// Version now lives on the app project itself (not a shared file); Copyright is a solution-wide
// default in the repo root's Directory.Build.props. See CLAUDE.md's "Marketing/download website"
// section - Solution Items/CommonInfo.cs (the previous single source for both) was retired.
const CSPROJ_PATH = path.join(__dirname, "..", "..", "..", "MediaScout", "MediaScout.csproj");
const BUILD_PROPS_PATH = path.join(__dirname, "..", "..", "..", "Directory.Build.props");

module.exports = function () {
  const csproj = fs.readFileSync(CSPROJ_PATH, "utf8");
  const buildProps = fs.readFileSync(BUILD_PROPS_PATH, "utf8");

  const versionMatch = csproj.match(/<Version>([\d.]+)<\/Version>/);
  const copyrightMatch = buildProps.match(/<Copyright>([^<]*)<\/Copyright>/);

  return {
    version: versionMatch ? versionMatch[1] : "",
    copyright: copyrightMatch ? copyrightMatch[1] : "",
  };
};
