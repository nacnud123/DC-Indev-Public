using ImGuiNET;
using System.Numerics;

namespace DCI.UI;

/// <summary>Shown instead of closing when the game hits an unexpected error; the full error goes to a crash report file</summary>
public class ErrorScreen
{
    private const string FOLDER = "crash-reports";

    public event Action? OnBackToTitle;
    public event Action? OnQuit;

    private string mMessage = "";
    private string mReportPath = "";

    public void Show(Exception error)
    {
        Console.WriteLine(error);
        mMessage = $"{error.GetType().Name}: {error.Message}";

        try
        {
            Directory.CreateDirectory(FOLDER);
            mReportPath = Path.GetFullPath(Path.Combine(FOLDER, $"crash_{DateTime.Now:yyyy-MM-dd_HH.mm.ss}.txt"));
            File.WriteAllText(mReportPath, $"{DateTime.Now}\n\n{error}\n");
        }
        catch (IOException)
        {
            mReportPath = "";
        }
    }

    public void Render()
    {
        var display = ImGui.GetIO().DisplaySize;
        ImGui.SetNextWindowPos(Vector2.Zero);
        ImGui.SetNextWindowSize(display);
        ImGui.PushStyleColor(ImGuiCol.WindowBg, new Vector4(0.12f, 0.02f, 0.02f, 1f));
        ImGui.Begin("ErrorScreen", ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoMove |
                                   ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoBringToFrontOnFocus);

        float cx = display.X * 0.5f, cy = display.Y * 0.5f;

        ImGui.PushFont(ImGuiController.FontLarge);
        Centered("Something went wrong", cy - 110f, new Vector4(1f, 0.45f, 0.4f, 1f));
        ImGui.PopFont();

        Centered(mMessage, cy - 55f, new Vector4(0.9f, 0.9f, 0.9f, 1f));
        Centered(mReportPath.Length > 0 ? $"Details saved to {mReportPath}" : "Details were printed to the console",
            cy - 30f, new Vector4(0.6f, 0.6f, 0.6f, 1f));

        var size = new Vector2(200f, 40f);
        ImGui.SetCursorPos(new Vector2(cx - size.X - 8f, cy + 20f));
        if (GuiTextures.Button("Back to Title", size))
        {
            OnBackToTitle?.Invoke();
        }

        ImGui.SetCursorPos(new Vector2(cx + 8f, cy + 20f));
        if (GuiTextures.Button("Quit Game", size))
        {
            OnQuit?.Invoke();
        }

        ImGui.End();
        ImGui.PopStyleColor();
    }

    private static void Centered(string text, float y, Vector4 colour)
    {
        float width = ImGui.CalcTextSize(text).X;
        ImGui.SetCursorPos(new Vector2((ImGui.GetWindowSize().X - width) * 0.5f, y));
        ImGui.TextColored(colour, text);
    }
}
