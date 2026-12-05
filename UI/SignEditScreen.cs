using System.Text;
using ImGuiNET;
using DCI.BlockEntities;

namespace DCI.UI;

public class SignEditScreen
{
    public bool IsOpen { get; private set; }

    public Action<Vector3i, string[]>? OnSaved;
    private Vector3i mPosition;
    private readonly byte[][] mLineBuffers = { new byte[16], new byte[16], new byte[16], new byte[16] };

    public void Open(Vector3i pos, string[] existingLines)
    {
        IsOpen = true;
        mPosition = pos;
        for (int i = 0; i < 4; i++)
        {
            Array.Clear(mLineBuffers[i]);
            var bytes = Encoding.ASCII.GetBytes(existingLines[i] ?? "");
            Array.Copy(bytes, mLineBuffers[i], Math.Min(bytes.Length, 15));
        }
    }

    public void Render()
    {
        var io = ImGui.GetIO();
        ImGui.SetNextWindowPos(io.DisplaySize / 2f, ImGuiCond.Always, new Vector2(.5f, .5f));
        ImGui.Begin("Edit Sign", ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoCollapse);

        for (int i = 0; i < 4; i++)
        {
            ImGui.InputText($"Line {i + 1}", mLineBuffers[i], 16);
        }

        if (GuiTextures.Button("Done") || ImGui.IsKeyPressed(ImGuiKey.Enter))
        {
            Close(save: true);
        }
        ImGui.SameLine();
        if (GuiTextures.Button("Cancel") || ImGui.IsKeyPressed(ImGuiKey.Escape))
        {
            Close(save: false);
        }

        ImGui.End();
    }

    private void Close(bool save)
    {
        if (save)
        {
            var sign = BlockEntityManager.GetOrCreateSign(mPosition);
            for (int i = 0; i < 4; i++)
            {
                sign.Lines[i] = Encoding.ASCII.GetString(mLineBuffers[i]).TrimEnd('\0');
            }

            OnSaved?.Invoke(mPosition, sign.Lines);
        }

        IsOpen = false;
    }
    
}