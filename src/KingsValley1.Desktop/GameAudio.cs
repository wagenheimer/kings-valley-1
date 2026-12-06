using System.Diagnostics;
using Wagenheimer.MsxAudio.Playback;
using Wagenheimer.MsxAudio.Mixing;
using Wagenheimer.MsxAudio.MonoGame;
using Wagenheimer.MsxAudio.Songs;

namespace KingsValley1.Desktop;

/// <summary>KV1 event policy over the shared MSX audio engine and player used by KV2, with a smaller stream queue.</summary>
internal sealed class GameAudio : IDisposable
{
    private readonly MsxAudioLibrary _library;
    private readonly MsxAudioEngine _engine = null!;
    private readonly MsxAudioPlayer? _player;
    private bool _resumeStageMusic;
    private const int SampleRate = 48000, ChunkFrames = 512, QueueBuffers = 3;
    public double QueueMilliseconds => 1000.0*ChunkFrames*QueueBuffers/SampleRate;
    public double MaxUpdateMilliseconds { get; private set; }
    public double MaxDispatchMilliseconds { get; private set; }
    public Dictionary<int,int> Played { get; } = [];
    public Dictionary<int,double> MaxDispatchBySound { get; } = [];
    public int Updates { get; private set; }
    public string? CurrentSong => _engine.CurrentSongId;
    public bool MusicPlaying => _engine.IsPlaying;
    public bool MusicEnabled { get; private set; } = true;
    public bool SoundEffectsEnabled { get; private set; } = true;

    public GameAudio(string packagePath, string sourceSha1, string? profileName = null, bool musicEnabled = true, bool soundEffectsEnabled = true)
    {
        MusicEnabled = musicEnabled;
        SoundEffectsEnabled = soundEffectsEnabled;
        _library = MsxAudioLibrary.Load(packagePath);
        try
        {
            if (_library.Manifest.Identity is not { Complete: true } identity || identity.RomSha1 != sourceSha1)
                throw new InvalidDataException("The audio package must match the selected cartridge.");
            _engine = new MsxAudioEngine(_library, AudioProfile.ByName(
                profileName ?? Environment.GetEnvironmentVariable("KINGSVALLEY1_AUDIO_PROFILE") ?? "original"),SampleRate);
            _engine.PreloadSamples();
            // A frame capture renders the sound offline, frame by frame, so it stays in step with the saved frames.
            if (!FrameCapture.Active)
            {
                _player = new MsxAudioPlayer(_engine,ChunkFrames) { QueuedBuffers = QueueBuffers };
                _player.Start();
            }
        }
        catch { _player?.Dispose(); _engine?.Dispose(); _library.Dispose(); throw; }
        Console.WriteLine($"Audio ready: shared MSX audio engine/player, {_engine.Profile.Name} profile, {_library.Songs.Count} music entries and {_library.Clips.Count} effects; queue={QueueMilliseconds:F1} ms.");
    }

    public void SetMusicEnabled(bool enabled)
    {
        MusicEnabled = enabled;
        if (!enabled) { _resumeStageMusic = false; StopSong(); }
    }

    public void SetSoundEffectsEnabled(bool enabled)
    {
        SoundEffectsEnabled = enabled;
        if (!enabled) StopAllSamples();
    }

    public void Play(int originalId,bool resumeAfterMusic=true)
    {
        if (originalId == 0)
        {
            _resumeStageMusic=false; StopSong(); StopAllSamples(); return;
        }
        long started = Stopwatch.GetTimestamp();
        if (originalId == 2)
        {
            StopAllSamples();
            Played[2]=Played.GetValueOrDefault(2)+1;
            return;
        }
        var sound = _library.FindByOriginalId(originalId)
            ?? throw new InvalidDataException($"The audio package is missing native sound {originalId}.");
        if (sound.Music)
        {
            if (!MusicEnabled) return;
            if (originalId == 11 && _engine.IsPlaying && (_engine.CurrentSongId == sound.Id || (_resumeStageMusic && _engine.CurrentSongId == "start_game")))
                return;
            _resumeStageMusic=originalId==20 || originalId==13 && resumeAfterMusic;
            StopAllSamples();
            PlaySong(sound.Id, originalId == 11);
        }
        else
        {
            if (!SoundEffectsEnabled) return;
            // Native channel 3 has a single effect owner; a new effect replaces the falling voice.
            StopAllSamples();
            PlaySample(sound.Id);
        }
        double elapsed=Stopwatch.GetElapsedTime(started).TotalMilliseconds;
        MaxDispatchMilliseconds=Math.Max(MaxDispatchMilliseconds,elapsed);
        MaxDispatchBySound[originalId]=Math.Max(MaxDispatchBySound.GetValueOrDefault(originalId),elapsed);
        Played[originalId] = Played.GetValueOrDefault(originalId) + 1;
    }

    public void Update()
    {
        long started=Stopwatch.GetTimestamp();
        if (_resumeStageMusic && !_engine.IsPlaying) Play(11);
        _player?.Update(); Updates++;
        MaxUpdateMilliseconds=Math.Max(MaxUpdateMilliseconds,Stopwatch.GetElapsedTime(started).TotalMilliseconds);
    }
    private void StopSong() { if (_player != null) _player.StopSong(); else _engine.StopSong(); }
    private void StopAllSamples() { if (_player != null) _player.StopAllSamples(); else _engine.StopAllSamples(); }
    private void PlaySong(string id, bool loop) { if (_player != null) _player.PlaySong(id, loop); else _engine.PlaySong(id, loop); }
    private void PlaySample(string id) { if (_player != null) _player.PlaySample(id); else _engine.PlaySample(id); }

    // Offline sound of a frame capture: one 60th of a second per drawn frame, silence while no cartridge sound is loaded.
    private const int CaptureFramesPerTick = SampleRate / 60;
    private static readonly List<short> CaptureMix = [];
    private static readonly float[] CaptureBlock = new float[CaptureFramesPerTick * 2];

    /// <summary>Renders the sound of one drawn frame of a capture.</summary>
    public static void RenderCaptureFrame(GameAudio? audio)
    {
        if (!FrameCapture.Active) return;
        if (audio != null) audio._engine.Render(CaptureBlock, CaptureFramesPerTick);
        else Array.Clear(CaptureBlock);
        // The engine renders every frame so music keeps its place; only saved frames add to the WAV.
        if (!FrameCapture.SavesCurrentFrame) return;
        foreach (float sample in CaptureBlock) CaptureMix.Add((short)Math.Clamp(sample * short.MaxValue, short.MinValue, short.MaxValue));
    }

    /// <summary>Writes the capture's sound as 16-bit stereo WAV beside the frames.</summary>
    public static void SaveCaptureMix()
    {
        if (!FrameCapture.Active || CaptureMix.Count == 0) return;
        string path = Path.Combine(FrameCapture.OutputDirectory!, "audio.wav");
        using var writer = new BinaryWriter(File.Create(path));
        int bytes = CaptureMix.Count * 2;
        writer.Write("RIFF"u8); writer.Write(36 + bytes); writer.Write("WAVE"u8);
        writer.Write("fmt "u8); writer.Write(16); writer.Write((short)1); writer.Write((short)2); writer.Write(SampleRate);
        writer.Write(SampleRate * 4); writer.Write((short)4); writer.Write((short)16);
        writer.Write("data"u8); writer.Write(bytes);
        foreach (short sample in CaptureMix) writer.Write(sample);
        Console.WriteLine($"[Capture] sound written: {path} ({CaptureMix.Count / 2 / (double)SampleRate:F2} s)");
    }

    public void Dispose() { _player?.Dispose(); _engine.Dispose(); _library.Dispose(); }
}
