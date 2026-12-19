# Security policy

## Reporting privately

For a suspected vulnerability, use **Security → Report a vulnerability** on GitHub if available. See [GitHub’s private reporting instructions](https://docs.github.com/en/code-security/security-advisories/guidance-on-reporting-and-writing-information-about-vulnerabilities/privately-reporting-a-security-vulnerability).

If the button is unavailable, ask the maintainer to enable private reporting in a public issue titled **Private reporting channel requested**. Include no technical details or attachments. Wait for a private channel before sending the report.

In private, include the affected commit or build, Windows version, impact, minimal reproduction with synthetic files, and any workaround. Never send live credentials, an actual backup, a home address, private photographs or precise orchard coordinates. If a credential was exposed, revoke or rotate it promptly.

## Scope and support

Reports about the current main branch are welcome. Include older build information if relevant. No release support schedule or response deadline has been established.

Examples include a restore writing outside the intended folder, unexpected disclosure of local records, or unsafe handling of crafted images or archives. Use ordinary bug reports for non-sensitive reliability issues.

## Protecting an orchard

- Restrict access to the application folder, `Data/`, exported ZIPs and automatic recovery copies. Treat them as sensitive. Store backups on a protected device.
- Restore only trusted archives. Test recovery in a separate writable directory. Use trusted PDF sources and check hashes with [restore-books.ps1](src/restore-books.ps1).
- Local builds can embed precise coordinates and copyrighted material. Review binaries, screenshots, logs and image metadata before sharing.
- Git ignore rules do not remove tracked content or earlier versions. Check branches, history, author details and artifacts before widening repository access.
- Online map tile requests and the local tile cache can reveal viewed areas. Select Local map for private offline use.
