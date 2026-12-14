# SplashTheMusical.ReindeerRenderingKernel

The layered graph layout engine of [SplashTheMusical](https://github.com/ipjohnson/SplashTheMusical), the engine of its
layout `elk`. It is derived from the layered algorithm of the [Eclipse Layout Kernel](https://github.com/eclipse-elk/elk)
(ELK) 0.12.1, the version the elkjs that mermaid.js uses is built from.

The package has no public API. `SplashTheMusical` references it, so a host that installs `SplashTheMusical` gets the
engine without registering anything:

```bash
dotnet add package SplashTheMusical --prerelease
```

The package is AOT compatible. It depends on `SplashTheMusical.Layout`.

## License

`EPL-2.0 OR GPL-3.0-or-later`, ELK's licence: the Eclipse Public License 2.0, with GPL-3.0 as a secondary licence. The
package holds ELK's `LICENSE.md` and `NOTICE.md`. The other packages of SplashTheMusical are MIT licensed.
