# Security Policy

## Supported versions

This is a small hobby game. Only the latest commit on the `main` branch is
supported. There are no long-term support branches.

| Version | Supported |
| --- | --- |
| Latest `main` | Yes |
| Older commits | No |

## What counts as a security issue

The game runs locally, reads no files you do not give it, and makes no network
connections. The things worth reporting are therefore:

- A crash or hang that a crafted command-line argument or window action can
  trigger.
- Undefined behaviour in the unsafe OpenGL interop code (`Render/GL.cs` and the
  `unsafe` blocks) that could corrupt memory.
- A build step or dependency that pulls in something unexpected.

Ordinary gameplay bugs and visual glitches are not security issues. Please open
a normal GitHub issue for those.

## How to report

Use GitHub's private reporting: on the repository, open the **Security** tab and
choose **Report a vulnerability**. This opens a private advisory that only the
maintainer can see. Do not open a public issue for a suspected vulnerability.

Please include the commit you tested, your OS and GPU, the exact steps, and what
you expected versus what happened.

## What to expect

This is maintained in spare time, so there is no guaranteed response time. A
report will be looked at, and a fix, if one is warranted, will land on `main`.

## Note on reverse engineering

This project is open source under the MIT licence: the full source is published,
and the licence permits anyone to read, build, modify and redistribute it. There
is deliberately no attempt to obfuscate the code or prevent inspection, because
that would contradict the licence and is not possible for published source. If
you need a closed, protected build, this repository is not it.
