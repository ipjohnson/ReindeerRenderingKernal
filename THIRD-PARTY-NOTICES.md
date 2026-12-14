# Third-party notices

The ELK recordings in `corpus` are of diagrams from the following projects. The recordings come from
[SplashTheMusical](https://github.com/ipjohnson/SplashTheMusical).

## mermaid

The `corpus/*/docs-*`, `corpus/*/e2e-*` and `corpus/*/parser-*` recordings are of diagrams from
[mermaid-js/mermaid](https://github.com/mermaid-js/mermaid). `corpus/SOURCE.txt` names the tag and commit they come
from, and holds mermaid's MIT license, which they are under.

## Mermaider

The `corpus/*/mermaider-*` recordings are of the hand-written cases, gallery examples and spec test sources of
[nullean/mermaider](https://github.com/nullean/mermaider).

```
MIT License

Copyright (c) 2025 Nullean

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

## Third-party corpus cases

The `corpus/*/gh-*` and `corpus/*/ms-*` recordings are of Mermaid diagrams copied from public GitHub repositories.
`corpus/third-party.tsv` names the repository, commit, path, SPDX licence and URL of each case. Each case is under the
licence of its repository: MIT, Apache-2.0, BSD-2-Clause, BSD-3-Clause, ISC, Unlicense, CC0-1.0, CC-BY-4.0 or a public
domain dedication. The licence file of each repository, with its copyright notice, is in
`corpus/third-party/<owner>/<repository>`, beside the `NOTICE` file of an Apache-2.0 repository that has one. The
attribution a CC-BY-4.0 case requires is its row of `corpus/third-party.tsv`, which names its source and its licence.
