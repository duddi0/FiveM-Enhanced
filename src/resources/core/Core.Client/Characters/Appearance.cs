using CitizenFX.FiveM.Client;
using CitizenFX.FiveM.Shared.Script;
using Core.Shared;
using System.Text.Json;

namespace Core.Client;

public sealed partial class ClientMain
{
    private int[] _look = [];
    private int[]? _draft;
    private int _row;
    private bool _firstLook, _saving, _editorLoop;
    private int _sentAt;
    private static readonly int[] Components = [2,11,3,8,4,6];
    private static readonly int[] Indices = [4,9,10,11,12,13];

    private static void ApplyLook(int[] v)
    {
        var ped = Native.PlayerPedId();
        Native.SetPedHeadBlendData(ped,v[0],v[1]+21,0,v[0],v[1]+21,0,v[2]/10f,v[3]/10f,0,false);
        Native.SetPedFaceFeature(ped,0,(v[7]-10)/10f);
        Native.SetPedFaceFeature(ped,13,(v[8]-10)/10f);
        for (var i=0; i<Components.Length; i++)
        {
            var part = Components[i];
            var drawable = v[Indices[i]];
            if (drawable < Native.GetNumberOfPedDrawableVariations(ped, part))
                Native.SetPedComponentVariation(ped,part,drawable,0,0);
        }
        Native.SetPedHairColor(ped,v[5],v[5]);
        Native.SetPedEyeColor(ped,v[6]);
    }

    [OnCommand("look")]
    private void Customize()
    {
        if (_character != null && !_isSpawning && !_panelOpen && !_fly && !_frozen && _watch == 0
            && !Native.IsPedInAnyVehicle(Native.PlayerPedId(),false)) OpenLook();
    }

    private void OpenLook()
    {
        if (_draft != null) return;
        _draft = (int[])_look.Clone();
        _row = 0;
        Native.FreezeEntityPosition(Native.PlayerPedId(),true);
        _ = EditorLoopAsync();
    }

    private void CloseLook(bool save)
    {
        if (_draft == null) return;
        if (save) _look = _draft;
        else ApplyLook(_look);
        _draft = null;
        _saving = false;
        Native.FreezeEntityPosition(Native.PlayerPedId(),_frozen || _fly);
    }

    [OnNetEvent("core:look:result")]
    private void Saved(bool ok)
    {
        if (!_saving) return;
        _saving = false;
        if (ok) CloseLook(true);
        ShowToast("Appearance",ok ? "Saved. Use /look to edit." : "Could not save. Try again.");
    }

    private static void Label(string text,float y,float size=0.33f)
    {
        Native.SetTextFont(0);
        Native.SetTextScale(size,size);
        Native.SetTextColour(245,248,255,255);
        Native.BeginTextCommandDisplayText("STRING");
        Native.AddTextComponentSubstringPlayerName(text);
        Native.EndTextCommandDisplayText(.064f,y,0);
    }

    private async Task EditorLoopAsync()
    {
        if (_editorLoop) return;
        _editorLoop = true;
        try
        {
            while (_draft != null)
            {
                EditorFrame();
                await API.Delay(0);
            }
        }
        finally { _editorLoop = false; }
    }

    private void EditorFrame()
    {
        if (_draft == null) return;
        Native.DisableAllControlActions(0);
        Native.DrawRect(.18f,.444f,.26f,.664f,11,17,28,230,false);
        Label("CHARACTER   /   APPEARANCE",.13f,.42f);
        for(var i=0;i<_draft.Length;i++)
        {
            var y=.196f+i*.035f;
            if(i==_row) Native.DrawRect(.18f,y+.013f,.248f,.034f,19,105,149,250,false);
            Label($"{CharacterData.Labels[i]}     <  {_draft[i]}  >",y);
        }
        Label("Arrows   Edit     Q / E   Rotate",.695f);
        Label(_saving ? "Saving..." : "Enter   Save     Backspace   Cancel",.729f);
        if (_saving)
        {
            if (Native.GetGameTimer()-_sentAt > 10000) Saved(false);
            return;
        }
        static bool Press(int id) => Native.IsDisabledControlJustPressed(0,id);
        var ped=Native.PlayerPedId();
        var rotate=(Native.IsDisabledControlPressed(0,44)?1:0)-(Native.IsDisabledControlPressed(0,38)?1:0);
        if (rotate!=0) Native.SetEntityHeading(ped,Native.GetEntityHeading(ped)+rotate*100*Native.GetFrameTime());
        _row=(_row+_draft.Length+(Press(173)?1:0)-(Press(172)?1:0))%_draft.Length;
        var delta=(Press(175)?1:0)-(Press(174)?1:0);
        if(delta!=0)
        {
            var count=CharacterData.Limits[_row]+1;
            var index=Array.IndexOf(Indices,_row);
            if(index>=0) count=Math.Max(1,Math.Min(count,Native.GetNumberOfPedDrawableVariations(ped,Components[index])));
            _draft[_row]=(_draft[_row]+count+delta)%count;
            ApplyLook(_draft);
        }
        if(Press(177)) CloseLook(false);
        else if(Press(191))
        {
            _saving=true;
            _sentAt=Native.GetGameTimer();
            API.EmitServer("core:look:save",JsonSerializer.Serialize(_draft));
        }
    }
}
