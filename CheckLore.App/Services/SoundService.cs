using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Timers;
using NAudio.Wave;

namespace CheckLore.App.Services;

public sealed class SoundTrack
{
    public string FileName { get; init; } = "";
    public string Label { get; init; } = "";
    public string Path { get; init; } = "";
    public override string ToString() => Label;
}

public sealed class SoundService : IDisposable
{
    private readonly object _lock = new();
    private IWavePlayer? _output;
    private AudioFileReader? _reader;
    private Timer? _fadeTimer;
    private float _targetVolume;
    private bool _isPlaying;

    public IReadOnlyList<SoundTrack> Tracks { get; private set; } = Array.Empty<SoundTrack>();
    public bool IsPlaying { get { lock (_lock) return _isPlaying; } }
    public float Volume { get; private set; } = 0.15f; // 0..1
    public string? CurrentFile { get; private set; }

    public event EventHandler? StateChanged;

    public void LoadTracks()
    {
        try
        {
            var baseDir = AppContext.BaseDirectory;
            var dir = Path.Combine(baseDir, "Assets", "Sounds");
            if (!Directory.Exists(dir)) dir = Path.Combine(baseDir, "Assets\\Sounds");
            if (!Directory.Exists(dir)) { Tracks = Array.Empty<SoundTrack>(); return; }

            Tracks = Directory.GetFiles(dir, "*.mp3")
                .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
                .Select(f =>
                {
                    var name = Path.GetFileName(f);
                    var label = Path.GetFileNameWithoutExtension(name).Replace('_', ' ').Replace('-', ' ').Trim();
                    if (label.Length > 0) label = char.ToUpperInvariant(label[0]) + label[1..];
                    return new SoundTrack { FileName = name, Label = label, Path = f };
                }).ToList();
        }
        catch { Tracks = Array.Empty<SoundTrack>(); }
    }

    public void SetVolume(float volume01)
    {
        Volume = Math.Clamp(volume01, 0f, 1f);
        lock (_lock)
        {
            _targetVolume = Volume;
            if (_reader != null && _fadeTimer == null && _isPlaying)
                _reader.Volume = Volume;
        }
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Play(string fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName)) return;
        var track = Tracks.FirstOrDefault(t => string.Equals(t.FileName, fileName, StringComparison.OrdinalIgnoreCase));
        if (track == null || !File.Exists(track.Path)) return;

        lock (_lock)
        {
            var switching = _isPlaying && _reader != null && !string.Equals(CurrentFile, fileName, StringComparison.OrdinalIgnoreCase);
            if (switching)
            {
                StartFade(0f, 400, () =>
                {
                    lock (_lock) { StopInternal(keepState: true); OpenAndPlay(track, fadeInMs: 3000); }
                });
                return;
            }

            if (_isPlaying && string.Equals(CurrentFile, fileName, StringComparison.OrdinalIgnoreCase))
                return;

            OpenAndPlay(track, fadeInMs: 3000);
        }
    }

    private void OpenAndPlay(SoundTrack track, int fadeInMs)
    {
        StopInternal(keepState: false);
        try
        {
            _reader = new AudioFileReader(track.Path) { Volume = 0f };
            var loop = new LoopStream(_reader);
            _output = new WaveOutEvent();
            _output.Init(loop);
            _output.Play();
            _isPlaying = true;
            CurrentFile = track.FileName;
            _targetVolume = Volume;
            StartFade(_targetVolume, fadeInMs, null);
        }
        catch
        {
            StopInternal(keepState: false);
        }
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Toggle(string selectedFile)
    {
        if (IsPlaying) Stop();
        else Play(selectedFile);
    }

    public void Stop()
    {
        lock (_lock)
        {
            if (!_isPlaying) return;
            StartFade(0f, 300, () => { lock (_lock) StopInternal(keepState: false); });
        }
    }

    private void StopInternal(bool keepState)
    {
        StopFade();
        try { _output?.Stop(); } catch { }
        try { _output?.Dispose(); } catch { }
        try { _reader?.Dispose(); } catch { }
        _output = null;
        _reader = null;
        if (!keepState)
        {
            _isPlaying = false;
            // CurrentFile оставляем, чтобы помнить выбор
            StateChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private void StartFade(float target, int durationMs, Action? onDone)
    {
        StopFade();
        if (_reader == null) { onDone?.Invoke(); return; }
        var start = _reader.Volume;
        var diff = target - start;
        if (Math.Abs(diff) < 0.001f || durationMs <= 0)
        {
            _reader.Volume = Math.Clamp(target, 0f, 1f);
            onDone?.Invoke();
            return;
        }
        var started = DateTime.UtcNow;
        _fadeTimer = new Timer(30) { AutoReset = true };
        _fadeTimer.Elapsed += (_, _) =>
        {
            lock (_lock)
            {
                if (_fadeTimer == null || _reader == null) return;
                var t = Math.Min(1.0, (DateTime.UtcNow - started).TotalMilliseconds / durationMs);
                var eased = 1 - Math.Pow(1 - t, 2);
                _reader.Volume = (float)Math.Clamp(start + diff * eased, 0, 1);
                if (t >= 1)
                {
                    StopFade();
                    if (_reader != null) _reader.Volume = Math.Clamp(target, 0f, 1f);
                    onDone?.Invoke();
                }
            }
        };
        _fadeTimer.Start();
    }

    private void StopFade()
    {
        try { _fadeTimer?.Stop(); _fadeTimer?.Dispose(); } catch { }
        _fadeTimer = null;
    }

    public void Dispose()
    {
        lock (_lock) StopInternal(keepState: false);
    }

    // Простая петля для AudioFileReader
    private sealed class LoopStream : WaveStream
    {
        private readonly WaveStream _source;
        public LoopStream(WaveStream source) => _source = source;
        public override WaveFormat WaveFormat => _source.WaveFormat;
        public override long Length => _source.Length;
        public override long Position { get => _source.Position; set => _source.Position = value; }
        public override int Read(byte[] buffer, int offset, int count)
        {
            var read = _source.Read(buffer, offset, count);
            if (read == 0)
            {
                _source.Position = 0;
                read = _source.Read(buffer, offset, count);
            }
            return read;
        }
    }
}
