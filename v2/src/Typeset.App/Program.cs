using Typeset.App.Word;

namespace Typeset.App;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Contains("--probe-word"))
            return ProbeWord();
        return 0;
    }

    private static int ProbeWord()
    {
        AttachConsole(-1);
        using WordSession? word = WordSession.TryAttach();
        if (word is null)
        {
            Console.WriteLine("Word is not running.");
            return 1;
        }
        using (Dispatch app = Dispatch.GetActive("Word.Application")!)
        using (Dispatch sel = app.GetObject("Selection"))
        using (Dispatch font = sel.GetObject("Font"))
            Console.WriteLine($"Selection.Font.Name = {font.Get("Name")}");
        using (word.UndoRecord("Typeset: Probe"))
            word.Selection.FontName = "Courier New";
        Console.WriteLine("Set Courier New.");
        return 0;
    }

    [System.Runtime.InteropServices.DllImport("kernel32.dll")]
    private static extern bool AttachConsole(int processId);
}
