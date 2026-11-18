namespace Typeset.Core;

/// <summary>Write-only view of the Word properties Typeset sets. A later task maps it onto Selection via COM.</summary>
public interface IFormatTarget
{
    string FontName { set; }
    float FontSize { set; }
    bool Bold { set; }
    bool Italic { set; }
    int FontColor { set; }
    int Alignment { set; }
    float SpaceBefore { set; }
    float SpaceAfter { set; }
    int LineSpacingRule { set; }
    float LineSpacing { set; }
}
