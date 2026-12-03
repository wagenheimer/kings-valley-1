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
    private readonly MsxAudioPlayer _player = null!;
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
            _player = new MsxAudioPlayer(_engine,ChunkFrames) { QueuedBuffers = QueueBuffers };
            _player.Start();
        }
        catch { _player?.Dispose(); _engine?.Dispose(); _library.Dispose(); throw; }
        Console.WriteLine($"Audio ready: shared MSX audio engine/player, {_engine.Profile.Name} profile, {_library.Songs.Count} music entries and {_library.Clips.Count} effects; queue={QueueMilliseconds:F1} ms.");
    }

    public void SetMusicEnabled(bool enabled)
    {
        MusicEnabled = enabled;
        if (!enabled) { _resumeStageMusic = false; _player.StopSong(); }
    }

    public void SetSoundEffectsEnabled(bool enabled)
    {
        SoundEffectsEnabled = enabled;
        if (!enabled) _player.StopAllSamples();
    }

    public void Play(int originalId,bool resumeAfterMusic=true)
    {
        if (originalId == 0)
        {
            _resumeStageMusic=false; _player.StopSong(); _player.StopAllSamples(); return;
        }
        long started = Stopwatch.GetTimestamp();
        if (originalId == 2)
        {
            _player.StopAllSamples();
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
            _player.StopAllSamples();
            _player.PlaySong(sound.Id, loop: originalId == 11);
        }
        else
        {
            if (!SoundEffectsEnabled) return;
            // Native channel 3 has a single effect owner; a new effect replaces the falling voice.
            _player.StopAllSamples();
            _player.PlaySample(sound.Id);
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
        _player.Update(); Updates++;
        MaxUpdateMilliseconds=Math.Max(MaxUpdateMilliseconds,Stopwatch.GetElapsedTime(started).TotalMilliseconds);
    }
    public void Dispose() { _player.Dispose(); _engine.Dispose(); _library.Dispose(); }
}
