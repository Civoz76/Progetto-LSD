using UnityEngine;

#if UNITY_EDITOR
using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using UnityEngine.InputSystem;
using Debug = UnityEngine.Debug;
#endif

namespace ProjectLSD
{
    [DisallowMultipleComponent]
    public sealed class DebugCapture : MonoBehaviour
    {
#if UNITY_EDITOR
        [SerializeField, Range(15, 60)] int videoFrameRate = 30;
        [SerializeField, Tooltip("FFmpeg executable or full path if it isn't on PATH.")]
        string ffmpegExecutable = "ffmpeg";

        string frameDirectory, recordingName, encoder;
        int frameCount, recordingFrameRate, oldCaptureRate, oldTargetRate;
        int videoWidth, videoHeight;
        static string OutputDirectory => Path.GetFullPath(Path.Combine(Application.dataPath, "../Builds/Captures"));
        static string Timestamp() => DateTime.Now.ToString("yyyyMMdd-HHmmss-fff");
        static string FrameName(int frame) => $"frame-{frame:D06}.png";

        void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return;
            if (keyboard.fKey.wasPressedThisFrame) TakeScreenshot();
            if (!keyboard.vKey.wasPressedThisFrame) return;
            if (frameDirectory == null) StartRecording();
            else StopRecording();
        }

        void TakeScreenshot()
        {
            Directory.CreateDirectory(OutputDirectory);
            string path = Path.Combine(OutputDirectory, $"Project-LSD-{Timestamp()}.png");
            ScreenCapture.CaptureScreenshot(path);
            Debug.Log($"Screenshot requested: {path}");
        }

        void StartRecording()
        {
            encoder = FindEncoder();
            if (encoder == null)
            {
                Debug.LogError("Debug Capture: FFmpeg was not found. Set FFmpeg Executable in the Inspector.");
                return;
            }

            recordingName = $"Project-LSD-{Timestamp()}";
            string directory = Path.Combine(OutputDirectory, recordingName + "-frames");
            Directory.CreateDirectory(directory);
            frameDirectory = directory;
            frameCount = videoWidth = videoHeight = 0;
            recordingFrameRate = Mathf.Clamp(videoFrameRate, 15, 60);
            oldTargetRate = Application.targetFrameRate;
            oldCaptureRate = Time.captureFramerate;
            Application.targetFrameRate = recordingFrameRate;
            Time.captureFramerate = recordingFrameRate;
            StartCoroutine(CaptureFrames());
            Debug.Log("Debug Capture: recording. Press V to stop.");
        }

        IEnumerator CaptureFrames()
        {
            var endOfFrame = new WaitForEndOfFrame();
            string directory = frameDirectory;
            while (frameDirectory == directory)
            {
                yield return endOfFrame;
                if (frameDirectory != directory) yield break;

                var frame = ScreenCapture.CaptureScreenshotAsTexture();
                if (!frame) continue;
                if (frameCount == 0) { videoWidth = frame.width; videoHeight = frame.height; }
                if (frame.width != videoWidth || frame.height != videoHeight)
                {
                    Destroy(frame);
                    Debug.LogWarning("Debug Capture: Game View size changed. Saving the frames already captured.");
                    StopRecording();
                    yield break;
                }
                try
                {
                    File.WriteAllBytes(Path.Combine(directory, FrameName(frameCount)), frame.EncodeToPNG());
                    frameCount++;
                }
                catch (Exception error)
                {
                    Debug.LogError($"Debug Capture: {error.Message}");
                    StopRecording();
                }
                finally { Destroy(frame); }
            }
        }

        void StopRecording()
        {
            if (frameDirectory == null) return;
            string directory = frameDirectory;
            frameDirectory = null;
            Time.captureFramerate = oldCaptureRate;
            Application.targetFrameRate = oldTargetRate;
            if (frameCount == 0)
            {
                if (Directory.GetFileSystemEntries(directory).Length == 0) Directory.Delete(directory);
                return;
            }
            EncodeVideo(directory, recordingName, frameCount, recordingFrameRate);
        }

        void EncodeVideo(string directory, string name, int count, int fps)
        {
            string output = Path.Combine(OutputDirectory, name + ".mp4");
            var info = new ProcessStartInfo
            {
                FileName = encoder,
                WorkingDirectory = directory,
                Arguments = $"-nostdin -n -loglevel error -framerate {fps} -i frame-%06d.png " +
                    $"-frames:v {count} -c:v libx264 -preset fast -crf 18 -pix_fmt yuv420p " +
                    $"-vf pad=ceil(iw/2)*2:ceil(ih/2)*2 -movflags +faststart ../{name}.mp4",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardError = true
            };
            try
            {
                var process = new Process { StartInfo = info };
                process.ErrorDataReceived += (_, error) =>
                {
                    if (!string.IsNullOrEmpty(error.Data)) Debug.LogError($"FFmpeg: {error.Data}");
                };
                process.Exited += (sender, args) =>
                {
                    try
                    {
                        if (process.ExitCode != 0 || !File.Exists(output))
                        {
                            Debug.LogError($"Debug Capture: encoding failed. PNG frames retained in {directory}");
                            return;
                        }
                        for (int i = 0; i < count; i++) File.Delete(Path.Combine(directory, FrameName(i)));
                        if (Directory.GetFileSystemEntries(directory).Length == 0) Directory.Delete(directory);
                        Debug.Log($"Video saved: {output}");
                    }
                    catch (IOException error) { Debug.LogWarning($"Debug Capture: {error.Message}"); }
                    finally { process.Dispose(); }
                };
                process.Start();
                process.BeginErrorReadLine();
                process.EnableRaisingEvents = true;
                Debug.Log($"Debug Capture: encoding {count} frames to {output}");
            }
            catch (Exception error)
            {
                Debug.LogError($"Debug Capture: {error.Message}. PNG frames retained in {directory}");
            }
        }

        string FindEncoder()
        {
            if (string.IsNullOrWhiteSpace(ffmpegExecutable)) return null;
            if (File.Exists(ffmpegExecutable)) return Path.GetFullPath(ffmpegExecutable);
            string executable = Application.platform == RuntimePlatform.WindowsEditor &&
                !ffmpegExecutable.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
                ? ffmpegExecutable + ".exe" : ffmpegExecutable;
            foreach (string folder in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator))
            {
                string path = Path.Combine(folder.Trim().Trim('"'), executable);
                if (File.Exists(path)) return Path.GetFullPath(path);
            }
            return null;
        }

        void OnDisable() => StopRecording();
#endif
    }
}
