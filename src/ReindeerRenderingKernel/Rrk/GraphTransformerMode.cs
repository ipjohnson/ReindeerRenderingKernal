// SPDX-License-Identifier: EPL-2.0 OR GPL-3.0-or-later
namespace SplashTheMusical.Layout.Rrk;

/// <summary>
/// ELK's <c>GraphTransformer.Mode</c>. ELK's <c>DIRECTION_PREPROCESSOR</c> runs <see cref="ToInputDirection"/> and its
/// <c>DIRECTION_POSTPROCESSOR</c> runs <see cref="ToInternalLtr"/>, and the log names them so.
/// </summary>
internal enum GraphTransformerMode
{
	ToInternalLtr,
	ToInputDirection,
}
