// Node.js script to update version in HTML files based on latest_version_checker.json
const fs = require('fs');
const path = require('path');

// Path to the JSON file
const jsonFilePath = path.join(__dirname, 'media', 'latest_version_checker.json');

// Read the JSON file
try {
    const jsonData = fs.readFileSync(jsonFilePath, 'utf8');
    const versionInfo = JSON.parse(jsonData);

    // Get the version
    const version = versionInfo.latest_version;
    console.log(`Found version: ${version}`);

    const htmlFiles = [
        path.join(__dirname, 'index.html'),
        path.join(__dirname, 'index_vi.html')
    ].filter(file => fs.existsSync(file));

    // Update each HTML file
    htmlFiles.forEach(htmlFile => {
        console.log(`Processing: ${htmlFile}`);

        // Read the HTML file
        let htmlContent = fs.readFileSync(htmlFile, 'utf8');

        // Update version in hero badge (e.g. "⚡ Version 6.3 · Free & Open Source")
        htmlContent = htmlContent.replace(
            /(<div\s+class="hero-badge">[^<]*?(?:Version|Phiên bản)\s+)[\d.]+/,
            function (_match, prefix) { return prefix + version; }
        );

        // Update version in footer paragraph (e.g. "Version 6.3 | License: BSD")
        htmlContent = htmlContent.replace(
            /(<p>\s*(?:Version|Phiên bản)\s+)[\d.]+/,
            function (_match, prefix) { return prefix + version; }
        );

        // Update version in schema.org script
        htmlContent = htmlContent.replace(
            /("softwareVersion":\s*")[\d\.]+(")/g,
            `$1${version}$2`
        );

        // Write the updated content back to the file
        fs.writeFileSync(htmlFile, htmlContent);

        console.log(`Updated version in ${path.basename(htmlFile)}`);
    });

    console.log('Version update complete');

} catch (error) {
    console.error(`Error updating version: ${error.message}`);
}