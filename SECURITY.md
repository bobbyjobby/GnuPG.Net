# Security policy

Please **don't** open a public issue for security problems. Report them privately using GitHub's "Report a vulnerability" button on this repository.

Relevant areas include passphrase handling, command-line argument injection through file names or key ids, and anything that could make gpg run something other than what the caller intended.

GnuPG.Net runs the system's `gpg` executable. Vulnerabilities in GnuPG itself should be reported to the [GnuPG project](https://gnupg.org/documentation/security.html).
