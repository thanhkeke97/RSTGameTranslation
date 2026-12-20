// Node.js script to update version in HTML files based on latest_version_checker.json
const fs = require('fs');
const path = require('path');

// Path to the JSON file
const jsonFilePath = path.join(__dirname, 'media', 'latest_version_checker.json');

function replaceRequired(content, pattern, replacer, description) {
    // Reset lastIndex so the same validation also works for global patterns.
    pattern.lastIndex = 0;
    if (!pattern.test(content)) {
        throw new Error(`Could not find ${description}`);
    }
    pattern.lastIndex = 0;
    return content.replace(pattern, replacer);
}

// Read the JSON file
try {
    const jsonData = fs.readFileSync(jsonFilePath, 'utf8');
    const versionInfo = JSON.parse(jsonData);

    // A release script can pass APP_VERSION explicitly. Otherwise use the
    // public version checker, as the README/Pages automation does. Read the
    // raw token too, so a JSON value such as 6.0 is not reduced to 6 by JSON.parse.
    const requestedVersion = process.argv[2];
    const versionMatch = jsonData.match(/"latest_version"\s*:\s*"?(\d+(?:\.\d+)?)"?/);
    const rawVersion = requestedVersion || versionMatch?.[1] || String(versionInfo.latest_version);
    const version = !requestedVersion && /^\d+$/.test(String(rawVersion))
        ? `${rawVersion}.0`
        : String(rawVersion);
    if (!/^(?:0|[1-9]\d*)\.(?:\d|0[1-9]|[1-9][1-9])$/.test(version)) {
        throw new Error(`Invalid or non-canonical version: ${version}`);
    }
    console.log(`Found version: ${version}`);

    // Prepare and validate every update before writing any file. A missing
    // marker must fail the release instead of silently publishing partial metadata.
    const updates = [];
    const htmlFiles = [
        path.join(__dirname, 'index.html'),
        path.join(__dirname, 'index_vi.html')
    ];

    for (const htmlFile of htmlFiles) {
        if (!fs.existsSync(htmlFile)) {
            throw new Error(`HTML file not found: ${path.basename(htmlFile)}`);
        }
        console.log(`Processing: ${htmlFile}`);
        let htmlContent = fs.readFileSync(htmlFile, 'utf8');
        const fileName = path.basename(htmlFile);

        // Update version in hero badge (e.g. "⚡ Version 6.3 · Free & Open Source")
        htmlContent = replaceRequired(
            htmlContent,
            /(<div\s+class="hero-badge">[^<]*?(?:Version|Phiên bản)\s+)[\d.]+/,
            (_match, prefix) => prefix + version,
            `the hero version in ${fileName}`
        );

        // Update version in footer paragraph (e.g. "Version 6.3 | License: BSD")
        htmlContent = replaceRequired(
            htmlContent,
            /(<p>\s*(?:Version|Phiên bản)\s+)[\d.]+/,
            (_match, prefix) => prefix + version,
            `the footer version in ${fileName}`
        );

        // Update version in schema.org script
        htmlContent = replaceRequired(
            htmlContent,
            /("softwareVersion":\s*")[\d\.]+(")/g,
            (_match, prefix, suffix) => prefix + version + suffix,
            `the schema.org version in ${fileName}`
        );

        updates.push({ file: htmlFile, content: htmlContent });
    }

    // Keep the download documentation in the release archive in sync too.
    const readmeFiles = [
        { file: path.join(__dirname, 'README.md'), label: 'Version' },
        { file: path.join(__dirname, 'README_vi.md'), label: 'Phiên bản' }
    ];

    for (const { file, label } of readmeFiles) {
        if (!fs.existsSync(file)) {
            throw new Error(`README file not found: ${path.basename(file)}`);
        }
        let content = fs.readFileSync(file, 'utf8');
        const badgePattern = new RegExp(`\\[!\\[${label}\\]\\([^)]+\\)\\]`);
        content = replaceRequired(
            content,
            badgePattern,
            `[![${label}](https://img.shields.io/badge/version-${version}-blue.svg)]`,
            `the version badge in ${path.basename(file)}`
        );
        updates.push({ file, content });
    }

    for (const { file, content } of updates) {
        fs.writeFileSync(file, content);
        console.log(`Updated version in ${path.basename(file)}`);
    }

    console.log('Version update complete');

} catch (error) {
    console.error(`Error updating version: ${error.message}`);
    process.exitCode = 1;
}
