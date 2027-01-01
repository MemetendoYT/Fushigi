﻿using Fushigi.course;
using Fushigi.gl;
using Fushigi.gl.Bfres;
using Fushigi.param;
using Fushigi.rstb;
using Fushigi.ui.modal;
using Fushigi.ui.widgets;
using Fushigi.util;
using Fushigi.windowing;
using ImGuiNET;
using Silk.NET.Core;
using Silk.NET.OpenGL;
using Silk.NET.SDL;
using Silk.NET.Windowing;
using SixLabors.ImageSharp.Advanced;
using SixLabors.ImageSharp.PixelFormats;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace Fushigi.ui
{
    public partial class MainWindow : IPopupModalHost
    {
        public static readonly GLTaskScheduler mGLTaskScheduler = new();
        public static readonly PopupModalHost mModalHost = new();

        private ImFontPtr mDefaultFont;
        private readonly ImFontPtr mIconFont;

        private static readonly Dictionary<int, RawImage> Icons = [];
        public static bool reloadIni = false;
        public static bool reloadLevel = false;
        public static bool addNewArea = false;
        public static bool removeCurrentArea = false;
        public static float dpiScale = 0;
        public static float backupdpiScale = 0;
        private GL _gl;
        public static GLTexture2D FushigiIcon;
        public static GLTexture2D FushigiLogo;
        CourseScene? csSwitch;

        public MainWindow()
        {
        
            Logger.Logger.LogMessage("MainWindow", "Loading icons");

            unsafe
            {
                for (int i = 1; i < 10; i++)
                {
                    using var image = SixLabors.ImageSharp.Image.Load<Rgba32>(Path.Combine("res", $"icon{i}.png"));
                    var memoryGroup = image.GetPixelMemoryGroup();
                    Memory<byte> array = new byte[memoryGroup.TotalLength * sizeof(Rgba32)];
                    var block = MemoryMarshal.Cast<byte, Rgba32>(array.Span);
                    foreach (var memory in memoryGroup)
                    {
                        memory.Span.CopyTo(block);
                        block = block[memory.Length..];
                    }

                    Icons.Add(i, new RawImage(image.Width, image.Height, array));
                }
            }

            WindowManager.CreateWindow(out mWindow,
                onConfigureIO: () =>
                {
                    Logger.Logger.LogMessage("MainWindow", "Initializing Window");
                    unsafe
                    {
                        SetupImGuiStyle();
                        SetWindowIcon(1);

                        var io = ImGui.GetIO();

                        var nativeConfig = ImGuiNative.ImFontConfig_ImFontConfig();
                        var iconConfig = ImGuiNative.ImFontConfig_ImFontConfig();
                        var nativeConfigJP = ImGuiNative.ImFontConfig_ImFontConfig();

                        //Add a higher horizontal/vertical sample rate for global scaling.
                        nativeConfig->OversampleH = 8;
                        nativeConfig->OversampleV = 8;
                        nativeConfig->RasterizerMultiply = 1f;
                        nativeConfig->GlyphOffset = new Vector2(0);

                        nativeConfigJP->MergeMode = 1;
                        nativeConfigJP->PixelSnapH = 1;

                        iconConfig->MergeMode = 1;
                        iconConfig->OversampleH = 2;
                        iconConfig->OversampleV = 2;
                        iconConfig->RasterizerMultiply = 1f;
                        iconConfig->GlyphOffset = new Vector2(0);

                        uint dpi = 96;

                        [DllImport("User32.dll")]
                        static extern uint GetDpiForWindow(IntPtr hWnd);

                        var native = mWindow.Native;
                        _gl = GL.GetApi(mWindow);

                        FushigiIcon = GLTexture2D.Load(_gl, "res/icon_menu.png");
                        FushigiLogo = GLTexture2D.Load(_gl, "res/icon1.png");

                        if (OperatingSystem.IsWindows())
                        {
                            dpi = GetDpiForWindow(native.Win32!.Value.Hwnd);
                        }
                        backupdpiScale = dpi;

                        if (UserSettings.GetDPIOverride())
                        {
                            dpi = (uint)(96 * UserSettings.GetDPIVal());
                        }

                        if (dpi == 0)
                            dpi = 96;

                        dpiScale = dpi / 96f;

                        io.ConfigWindowsMoveFromTitleBarOnly = true;
                        io.ConfigMacOSXBehaviors = false;

                        ImGui.GetStyle().ScaleAllSizes(dpiScale);

                        float size = 16f * dpiScale;
                        backupSize = size;
                        CourseSelect.thumbnailSize *= dpiScale;
                        mDefaultFont = io.Fonts.AddFontFromFileTTF(
                            Path.Combine("res", "Font.ttf"),
                            size, nativeConfig, io.Fonts.GetGlyphRangesDefault());

                        io.Fonts.AddFontFromFileTTF(
                            Path.Combine("res", "NotoSansCJKjp-Medium.otf"),
                            size, nativeConfigJP, io.Fonts.GetGlyphRangesJapanese());

                        io.Fonts.Build();

                        //other fonts go here and follow the same schema
                        GCHandle rangeHandle = GCHandle.Alloc(new ushort[] { IconUtil.MIN_GLYPH_RANGE, IconUtil.MAX_GLYPH_RANGE, 0 }, GCHandleType.Pinned);
                        try
                        {
                            io.Fonts.AddFontFromFileTTF(
                                Path.Combine("res", "la-regular-400.ttf"),
                                size, iconConfig, rangeHandle.AddrOfPinnedObject());

                            io.Fonts.AddFontFromFileTTF(
                                Path.Combine("res", "la-solid-900.ttf"),
                                size, iconConfig, rangeHandle.AddrOfPinnedObject());

                            io.Fonts.AddFontFromFileTTF(
                                Path.Combine("res", "la-brands-400.ttf"),
                                size, iconConfig, rangeHandle.AddrOfPinnedObject());

                            io.Fonts.Build();
                        }
                        finally
                        {
                            if (rangeHandle.IsAllocated)
                                rangeHandle.Free();
                        }
                    }
                });
            mWindow.Load += () => WindowManager.RegisterRenderDelegate(mWindow, Render);
            mWindow.Closing += Close;
        }
        public void ReloadRomfs(GL gl)
        {
            if (UserSettings.GetRomfsReload() && UserSettings.GetAllowRomfsReload())
            {
                string romFSPath = UserSettings.GetRomFSPath();
                UserSettings.SetRomfsReload(false);
                    Task.Run(async () =>
                    {

                        if (mCurrentCourseName is null)
                            return;

                        if (await TryCloseCourse())
                        {
                           await ProgressBarDialog.ShowDialogForAsyncAction(
                           this,
                           "Preloading Thumbnails",
                           async (p) =>
                           {
                               await mModalHost.WaitTick();
                               await mGLTaskScheduler.Schedule(gl => RomFS.SetRoot(romFSPath, gl));
                           });
                            RomFS.clearBootupPack(gl);
                            await LoadParamDBWithProgressBar(this);
                            Logger.Logger.LogMessage("MainWindow", $"Reload course {mCurrentCourseName}!");
                            await LoadCourseWithProgressBar(mCurrentCourseName);
                            BfresCache.Clear();
                            CourseSave.saveStatus = true;
                        }
                    }).ConfigureAwait(false);
                }
              else
                UserSettings.SetRomfsReload(false);
              }
        public void SetWindowIcon(int id)
        {
            var icon = Icons[id];
            mWindow.SetWindowIcon(ref icon);
        }

        public async Task<bool> TryCloseCourse()
        {
            if (mSelectedCourseScene is not null &&
                CourseSave.HasUnsavedChanges())
            {
                var result = await CloseConfirmationDialog.ShowDialog(this);

                if (result == CloseConfirmationDialog.DialogResult.Yes)
                {
                    return true;
                }
                else
                    return false;
            }

            return true;
        }

        public async Task<bool> ResetCourse()
        {
            if (mSelectedCourseScene is not null)
            {
                var result = await ResetConfirmationDialog.ShowDialog(this);

                if (result == ResetConfirmationDialog.DialogResult.Yes)
                    return true;      
                else
                    return false;
            }

            return true;
        }

        public async Task<bool> RemoveArea()
        {
            if (mSelectedCourseScene is not null)
            {
                var result = await RemoveAreaConfirmationDialog.ShowDialog(this, "Remove Area", "Do you want to remove this area?\nThis action cannot be undone.");

                if (result == RemoveAreaConfirmationDialog.DialogResult.Yes)
                    return true;
                
                else
                    return false;
            }
            return true;
        }


        bool mSkipCloseTest = false;
        public void Close()
        {
            //prevent infinite loop
            if (mSkipCloseTest)
            {
                UserSettings.Save();
                return;
            }

            mWindow.IsClosing = false;

            Task.Run(async () =>
            {
                bool unsaved = courseScenes.Any(x => x.hasUnsavedChanges);

                if (unsaved)
                {
                    var result = await CloseConfirmationDialog.ShowDialog(this);
                    if (result != CloseConfirmationDialog.DialogResult.Yes)
                        return;
                }

                mSkipCloseTest = true;
                mWindow.Close();
            }).ConfigureAwait(false); //fire and forget
        }

        public static bool isRegenerate(bool Regenerate) {
            return Regenerate;
        }
        
        //TODO put this somewhere else
        public static Task LoadParamDBWithProgressBar(IPopupModalHost modalHost)
        {
            isRegenerate(true);
            return ProgressBarDialog.ShowDialogForAsyncAction(modalHost,
                    "Loading ParamDB",
                    async (p) =>
                    {
                        p.Report(("Creating task", 0));
                        await modalHost.WaitTick();
                        var task = ParamDB.sIsInit ? 
                        Task.Run(() => ParamDB.Reload(p)) : 
                        Task.Run(() => ParamDB.Load(p));
                        await task;
                    });
        }
 
        public async Task StartupRoutine()
        {
            await WaitTick();

            bool shouldShowPreferenceWindow = true;
            bool shouldShowWelcomeDialog = true;
            string romFSPath = UserSettings.GetRomFSPath();
            if (RomFS.IsValidRoot(romFSPath))
            {
                await ProgressBarDialog.ShowDialogForAsyncAction(this,
                    "Preloading Thumbnails",
                    async (p) =>
                    {
                        await mModalHost.WaitTick();
                        await mGLTaskScheduler.Schedule(gl => RomFS.SetRoot(romFSPath, gl));
                    });
                ChildActorParam.Load();

                if (!ParamDB.sIsInit)
                {
                    Console.WriteLine("Parameter database needs to be initialized...");

                    await LoadParamDBWithProgressBar(this);
                    await Task.Delay(500); 
                }

                string? latestCourse = UserSettings.GetLatestCourse();
                if (latestCourse != null && ParamDB.sIsInit)
                {
                    //wait for other pending dialogs to close
                    await mModalHost.WaitTick();
                    
                    await LoadCourseWithProgressBar(latestCourse);
                    shouldShowWelcomeDialog = false;
                }
            }

            ActorIconLoader.Init();

            if (!string.IsNullOrEmpty(RomFS.GetRoot()) &&
                !string.IsNullOrEmpty(UserSettings.GetModRomFSPath()))
            {
                shouldShowPreferenceWindow = false;
                shouldShowWelcomeDialog = false;
            }

            if (shouldShowWelcomeDialog)
            {
                await WelcomeMessage.ShowDialog(this);
                OpenCourse();
            }
        }
        public async Task reloadAfterAreaReset()
        {
            if (mCurrentCourseName is null)
                return;

            if (!await ResetCourse())
                return;

            await ProgressBarDialog.ShowDialogForAsyncAction(this,
                $"Loading {mCurrentCourseName}",
                async (p) =>
                {
                    mSelectedCourseScene.overwriteLevel(CourseScene.resetArea, mGLTaskScheduler);

                    Logger.Logger.LogMessage("MainWindow", $"Reload course {mCurrentCourseName}!");

                    var currentCourse = mSelectedCourseScene.course;

                    mSelectedCourseScene = await CourseScene.Create(
                        currentCourse,
                        mGLTaskScheduler,
                        mModalHost,
                        p);

                    CourseSave.saveStatus = true;
                });
        }

        public async Task removeArea()
        {
            await Task.Yield();
            if (mCurrentCourseName is null)
                return;

            if (!await RemoveArea())
                return;

            CourseSave.saveStatus = false;
            var selectedArea = mSelectedCourseScene.selectedArea;
            string areaName = selectedArea.GetName();
            mSelectedCourseScene.DeleteAreaFiles(areaName);
            mSelectedCourseScene.course.GetAreas().Remove(selectedArea);
            //mSelectedCourseScene.course.renameArea();
            //Course.updateStageParam = true;
        }

        internal void closeCourse(CourseScene cs)
        {
            courseScenes.Remove(cs);

            if (LevelViewport._courseScene == cs)
                LevelViewport._courseScene = null;

            mSelectedCourseScene = null;
            mCurrentCourseName = null;

            mGLTaskScheduler.Schedule(gl =>
            {
                cs.Dispose();
                ClearResources();
                GC.Collect();
            });
        }

        private void ClearResources()
        {
            foreach (var name in BfresCache.Cache.Keys.ToList())
            {
                bool stillUsed = courseScenes.Any(cs => cs.resourceFiles.Contains(name));
                if (stillUsed)
                    continue;

                var model = BfresCache.Cache[name];
                if (model.IsCompletedSuccessfully)
                    model.Result?.Dispose();

                BfresCache.Cache.Remove(name);
            }
        }

        public Task SaveRSTBWithProgressBar()
        {
            return ProgressBarDialog.ShowDialogForAsyncAction(this,
                "Saving RSTB",
                async (progress) =>
                {
                    try
                    {
                        await Task.Run(() => RSTB.LoadSizetable(progress));
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"Failed to save RSTB: {ex}");
                    }
                });
        }

        public Task LoadCourseWithProgressBar(string name)
        {
            return ProgressBarDialog.ShowDialogForAsyncAction(this,
                    $"Loading {name}",
                    async (p) =>
                    {
                        try
                        {
                            p.Report(("Loading course files", null));
                            await mModalHost.WaitTick();
                            bool isWorldMap = false;
                            if (name.Contains("World0"))
                                isWorldMap = true;

                            var course = new Course(name, isWorldMap);
                            p.Report(("Loading other resources (this temporarily freezes the app)", null));
                            await mModalHost.WaitTick();

                            //mSelectedCourseScene?.PreventFurtherRendering();
                            mSelectedCourseScene = await CourseScene.Create(course, mGLTaskScheduler, mModalHost, p);
                            csSwitch = mSelectedCourseScene;
                            for (int i = courseScenes.Count - 1; i >= 0; i--)
                            {
                                if (courseScenes[i].course.GetName() == name)
                                    courseScenes.RemoveAt(i);
                            }

                            courseScenes.Add(mSelectedCourseScene);
                            mCurrentCourseName = name;

                            string sCourseID = mSelectedCourseScene.course.GetName().Split("_")[0].Replace("Course", "");
                            if (int.TryParse(sCourseID, out int courseID))
                            {
                                if (RomFS.CourseNames.TryGetValue(courseID, out string? courseName))
                                {
                                    mCurrentLevelName = courseName;
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            Console.WriteLine($"Failed to load {name}: {ex}");
                        }
                    });
        }
        public static async Task UpdateEnglishNamesFromGitHub()
        {
            string hashPath = "res/translation_hash.txt";
            string jsonPath = "res/EnglishNames.json";

            string commitApiUrl =
                "https://api.github.com/repos/MemetendoYT/Fushigi-TranslationJSON/commits/main";


            string JsonUrl =
                "https://raw.githubusercontent.com/MemetendoYT/Fushigi-TranslationJSON/main/EnglishNames.json";

            using var client = new HttpClient();
            client.DefaultRequestHeaders.UserAgent.ParseAdd("FushigiTool/1.0");

            string remoteJson = await client.GetStringAsync(commitApiUrl);
            using var doc = JsonDocument.Parse(remoteJson);
            string remoteHash = doc.RootElement.GetProperty("sha").GetString();


            string localHash = null;
            if (File.Exists(hashPath))
                localHash = File.ReadAllText(hashPath).Trim();

            if (localHash != remoteHash)
            {
                string json = await client.GetStringAsync(JsonUrl);

                Directory.CreateDirectory("res");

                File.WriteAllText(jsonPath, json);


                File.WriteAllText(hashPath, remoteHash);

                Console.WriteLine("Translation JSON updated successfully.");
                return;
            }

            Console.WriteLine("No translation updates available.");
        }
        public static void SetupImGuiStyle()
        {
            var style = ImGui.GetStyle();

            var colors = style.Colors;

            style.Alpha = 1.0f;
            style.DisabledAlpha = 0.6f;
            style.WindowPadding = new Vector2(8f, 8f);
            style.WindowRounding = 11.5f;
            style.WindowBorderSize = 0.0f;
            style.WindowMinSize = new Vector2(50.0f, 50.0f);
            style.WindowTitleAlign = new Vector2(0.5f, 0.5f);
            style.WindowMenuButtonPosition = ImGuiDir.None;
            style.ChildRounding = 10.0f;
            style.ChildBorderSize = 1.0f;
            style.PopupRounding = 5.4f;
            style.PopupBorderSize = 1.0f;
            style.FrameRounding = 5.9f;
            style.FramePadding = new Vector2(4f, 6f);
            //style.ItemInnerSpacing = new Vector2(4f, 4f);
            //style.CellPadding = new Vector2(6f, 3f);
            //style.ColumnsMinSpacing = 6f;
            //style.ScrollbarSize = 15f;
            //style.ScrollbarRounding = 15f;
            //style.GrabMinSize = 6f;
            //style.GrabRounding = 20.0f;

            //style.TabRounding = 6f;
            //style.ColorButtonPosition = ImGuiDir.Right;
            //style.ButtonTextAlign = new Vector2(0.5f, 0.5f);

            var midblue = new Vector4(0.15f, 0.30f, 0.62f, 1.0f);
            var darkblue = new Vector4(0.09f, 0.19f, 0.40f, 1.0f);
            var lightblue = new Vector4(0.18f, 0.35f, 0.68f, 1.0f);
            var blue = new Vector4(0.19215686f, 0.41568627f, 0.87058824f, 1.0f);
            var gray = new Vector4(0.047058824f, 0.05490196f, 0.07058824f, 1.0f);
            var lightGray = new Vector4(0.16f, 0.17f, 0.20f, 1.0f);

            style.Colors[(int)ImGuiCol.Text] = new Vector4(1.0f, 1.0f, 1.0f, 1.0f);
            style.Colors[(int)ImGuiCol.TextDisabled] = new Vector4(0.45f, 0.52f, 0.70f, 1.0f);
            style.Colors[(int)ImGuiCol.WindowBg] = new Vector4(0.078431375f, 0.08627451f, 0.101960786f, 1.0f);
            style.Colors[(int)ImGuiCol.ChildBg] = new Vector4(0.09411765f, 0.101960786f, 0.11764706f, 1.0f);
            style.Colors[(int)ImGuiCol.PopupBg] = new Vector4(0.078431375f, 0.08627451f, 0.101960786f, 1.0f);
            style.Colors[(int)ImGuiCol.Border] = new Vector4(0.15686275f, 0.16862746f, 0.19215687f, 1.0f);
            style.Colors[(int)ImGuiCol.BorderShadow] = new Vector4(0.078431375f, 0.08627451f, 0.101960786f, 1.0f);
            style.Colors[(int)ImGuiCol.FrameBg] = new Vector4(0.17f, 0.19f, 0.24f, 1.0f);
            style.Colors[(int)ImGuiCol.FrameBgHovered] = new Vector4(0.22f, 0.25f, 0.31f, 1.0f);
            style.Colors[(int)ImGuiCol.FrameBgActive] = new Vector4(0.25f, 0.29f, 0.36f, 1.0f);
            style.Colors[(int)ImGuiCol.MenuBarBg] = new Vector4(0.09803922f, 0.105882354f, 0.12156863f, 1.0f);
            style.Colors[(int)ImGuiCol.ScrollbarBg] = new Vector4(0.047058824f, 0.05490196f, 0.07058824f, 1.0f);
            style.Colors[(int)ImGuiCol.ScrollbarGrab] = new Vector4(0.11764706f, 0.13333334f, 0.14901961f, 1.0f);
            style.Colors[(int)ImGuiCol.ScrollbarGrabHovered] = new Vector4(0.15686275f, 0.16862746f, 0.19215687f, 1.0f);
            style.Colors[(int)ImGuiCol.ScrollbarGrabActive] = new Vector4(0.11764706f, 0.13333334f, 0.14901961f, 1.0f);
            style.Colors[(int)ImGuiCol.CheckMark] = blue;
            style.Colors[(int)ImGuiCol.SliderGrab] = blue;
            style.Colors[(int)ImGuiCol.SliderGrabActive] = blue;
            style.Colors[(int)ImGuiCol.Button] = blue;
            style.Colors[(int)ImGuiCol.ButtonHovered] = new Vector4(0.18039216f, 0.1882353f, 0.19607843f, 1.0f);
            style.Colors[(int)ImGuiCol.ButtonActive] = new Vector4(0.15294118f, 0.15294118f, 0.15294118f, 1.0f);
            style.Colors[(int)ImGuiCol.Header] = new Vector4(0.14f, 0.16f, 0.21f, 1.0f);
            style.Colors[(int)ImGuiCol.HeaderHovered] = new Vector4(0.24f, 0.42f, 0.72f, 1.0f);
            style.Colors[(int)ImGuiCol.HeaderActive] = new Vector4(0.19f, 0.35f, 0.65f, 1.0f);
            style.Colors[(int)ImGuiCol.Separator] = new Vector4(0.35f, 0.38f, 0.45f, 1.0f);
            style.Colors[(int)ImGuiCol.SeparatorHovered] = new Vector4(0.45f, 0.48f, 0.55f, 1.0f);
            style.Colors[(int)ImGuiCol.SeparatorActive] = new Vector4(0.45f, 0.48f, 0.55f, 1.0f);
            style.Colors[(int)ImGuiCol.ResizeGrip] = new Vector4(0.14509805f, 0.14509805f, 0.14509805f, 1.0f);
            style.Colors[(int)ImGuiCol.ResizeGripHovered] = blue;
            style.Colors[(int)ImGuiCol.ResizeGripActive] = new Vector4(1.0f, 1.0f, 1.0f, 1.0f);
            style.Colors[(int)ImGuiCol.PlotLines] = new Vector4(0.52156866f, 0.6f, 0.7019608f, 1.0f);
            style.Colors[(int)ImGuiCol.PlotLinesHovered] = new Vector4(0.039215688f, 0.98039216f, 0.98039216f, 1.0f);
            style.Colors[(int)ImGuiCol.PlotHistogram] = blue;
            style.Colors[(int)ImGuiCol.PlotHistogramHovered] = blue;
            style.Colors[(int)ImGuiCol.TableHeaderBg] = new Vector4(0.047058824f, 0.05490196f, 0.07058824f, 1.0f);
            style.Colors[(int)ImGuiCol.TableBorderStrong] = new Vector4(0.35f, 0.38f, 0.45f, 1.0f);
            style.Colors[(int)ImGuiCol.TableBorderLight] = new Vector4(0.45f, 0.48f, 0.55f, 1.0f);
            style.Colors[(int)ImGuiCol.TableRowBg] = new Vector4(0.11764706f, 0.13333334f, 0.14901961f, 1.0f);
            style.Colors[(int)ImGuiCol.TableRowBgAlt] = new Vector4(0.09803922f, 0.105882354f, 0.12156863f, 1.0f);
            style.Colors[(int)ImGuiCol.TextSelectedBg] = new Vector4(0.9372549f, 0.9372549f, 0.9372549f, 1.0f);
            style.Colors[(int)ImGuiCol.DragDropTarget] = blue;
            style.Colors[(int)ImGuiCol.NavCursor] = blue;
            style.Colors[(int)ImGuiCol.NavWindowingHighlight] = blue;
            style.Colors[(int)ImGuiCol.NavWindowingDimBg] = new Vector4(0.19607843f, 0.1764706f, 0.54509807f, 0.5019608f);
            style.Colors[(int)ImGuiCol.ModalWindowDimBg] = new Vector4(0.19607843f, 0.1764706f, 0.54509807f, 0.5019608f);
            style.Colors[(int)ImGuiCol.TitleBg] = gray;
            style.Colors[(int)ImGuiCol.TitleBgActive] = gray;
            style.Colors[(int)ImGuiCol.TitleBgCollapsed] = lightGray;
            style.Colors[(int)ImGuiCol.Tab] = lightGray;
            style.Colors[(int)ImGuiCol.TabHovered] = lightblue;
            style.Colors[(int)ImGuiCol.TabSelected] = blue;    
            style.Colors[(int)ImGuiCol.TabDimmed] = lightGray;    
            style.Colors[(int)ImGuiCol.TabDimmedSelected] = blue;
        }

        public void OpenCourse()
        {
            Task.Run(async () =>
            {
                string? selectedCourse = await CourseSelect.ShowDialog(this, mCurrentCourseName);
                var existingScene = courseScenes.Find(x => x.course.GetName() == selectedCourse);
                if (selectedCourse is null || mCurrentCourseName == selectedCourse)
                    return;
                else if (existingScene != null)
                {
                    csSwitch = existingScene;
                    return;
                }

                mCurrentCourseName = selectedCourse;
                Logger.Logger.LogMessage("MainWindow", $"Selected course {mCurrentCourseName}!");
                await LoadCourseWithProgressBar(mCurrentCourseName);
                CourseSave.saveStatus = true;
            }).ConfigureAwait(false); //fire and forget
        }

        void DrawMainMenu()
        {
            if (ImGui.BeginMainMenuBar())
            {
                if (ImGui.BeginMenu(" "))
                {
                    if (ImGui.MenuItem("Settings"))
                        mIsShowPreferenceWindow = true;

                    ImGui.Separator();

                    if (ImGui.MenuItem("Regenerate Parameter Database", ParamDB.sIsInit))
                        _ = LoadParamDBWithProgressBar(this);

                    if (ImGui.MenuItem("Regenerate Sizetable", !string.IsNullOrEmpty(RomFS.GetRoot()) && !string.IsNullOrEmpty(UserSettings.GetModRomFSPath())))
                        SaveRSTBWithProgressBar();

                    ImGui.Separator();
                    if (ImGui.MenuItem("Update Translation JSON"))
                        UpdateEnglishNamesFromGitHub();

                    ImGui.Separator();

                    /* a ImGUI menu item that just closes the application */
                    if (ImGui.MenuItem("Close"))
                        mWindow.Close();

                    ImGui.EndMenu();
                }

                var min = ImGui.GetItemRectMin();
                var max = ImGui.GetItemRectMax();
                float buttonSize = max.Y - min.Y; // actual menu bar item height, not GetFrameHeight()
                float iconSize = buttonSize * 0.75f;

                Vector2 iconMin = new Vector2(
                    min.X + ((max.X - min.X) - iconSize) * 0.5f,  // center within FULL item width, not buttonSize
                    min.Y + (buttonSize - iconSize) * 0.5f
                );
                Vector2 iconMax = iconMin + new Vector2(iconSize, iconSize);

                ImGui.GetWindowDrawList().AddImage(
                    (IntPtr)FushigiIcon.ID,
                    iconMin,
                    iconMax
                );

                if (ImGui.BeginMenu("Course"))
                {
                    if (!string.IsNullOrEmpty(RomFS.GetRoot()) &&
                        !string.IsNullOrEmpty(UserSettings.GetModRomFSPath()))
                    {
                        if (ImGui.MenuItem("Open Course"))
                            OpenCourse();

                        // Reload Course
                        if (ImGui.MenuItem("Reload Course"))
                        {
                            Task.Run(async () =>
                            {
                                if (mCurrentCourseName is null)
                                    return;

                                if (await TryCloseCourse())
                                {
                                    Logger.Logger.LogMessage("MainWindow", $"Reload course {mCurrentCourseName}!");
                                    await LoadCourseWithProgressBar(mCurrentCourseName);
                                    CourseSave.saveStatus = true;
                                }
                            }).ConfigureAwait(false); //fire and forget
                        }


                        if (ImGui.MenuItem("Change Course Slot") && mSelectedCourseScene != null)
                            RenameLevel();


                        ImGui.Separator();

                        /* Saves the currently loaded course */
                        var text_color = mSelectedCourseScene == null ?
                                 ImGui.GetStyle().Colors[(int)ImGuiCol.TextDisabled] :
                                 ImGui.GetStyle().Colors[(int)ImGuiCol.Text];

                        ImGui.PushStyleColor(ImGuiCol.Text, ImGui.ColorConvertFloat4ToU32(text_color));

                        if (ImGui.MenuItem("Save") && mSelectedCourseScene != null)
                        {
                            //Ensure the romfs path is set for saving
                            if (!string.IsNullOrEmpty(UserSettings.GetModRomFSPath()))
                            {
                                if (CourseRail.checkForEmptyRails(mSelectedCourseScene))
                                    CourseRail.deleteEmptyRails(mSelectedCourseScene);
                                CourseSave.Save(false, mSelectedCourseScene.course);
                            }
                            else //Else configure the mod path
                            {
                                FolderDialog dlg = new FolderDialog();
                                if (dlg.ShowDialog("Select the romfs directory to save to."))
                                {
                                    Logger.Logger.LogMessage("MainWindow", $"Setting RomFS path to {dlg.SelectedPath}");
                                    UserSettings.SetModRomFSPath(dlg.SelectedPath);
                                    CourseSave.Save(false, mSelectedCourseScene.course);
                                }
                            }
                        }
                        if (ImGui.MenuItem("Save As") && mSelectedCourseScene != null)
                        {
                            FolderDialog dlg = new FolderDialog();
                            if (dlg.ShowDialog("Select the romfs directory to save to."))
                            {
                                UserSettings.SetModRomFSPath(dlg.SelectedPath);
                                CourseSave.Save(false, mSelectedCourseScene.course);
                            }
                        }
                    }
                    ImGui.PopStyleColor();

                    /* end Course menu */
                    ImGui.EndMenu();
                }

                if (ImGui.BeginMenu("Edit", mSelectedCourseScene != null))
                {
                    if (ImGui.MenuItem("Undo"))
                        mSelectedCourseScene?.Undo();

                    if (ImGui.MenuItem("Redo"))
                        mSelectedCourseScene?.Redo();

                    ImGui.Separator();

                    if (ImGui.MenuItem("Reset Area"))
                    {
                        CourseScene.blankLevel = true;
                    }

                    if (ImGui.MenuItem("Use this area as template"))
                    {
                        var area = mSelectedCourseScene.selectedArea;
                        area.mAreaParams.Save(null, "", "", true);
                        area.Save(null, "", true);
                    }

                    ImGui.Separator();

                    if (ImGui.MenuItem("Blank out baked collisions") && mSelectedCourseScene != null)
                    {
                        string directory = Path.Combine(UserSettings.GetModRomFSPath(), "Phive", "StaticCompoundBody");

                        if (!Directory.Exists(directory))
                            Directory.CreateDirectory(directory);

                        foreach (var area in mSelectedCourseScene.GetCourse().GetAreas())
                        {
                            var filePath = Path.Combine(directory, $"{area.GetName()}.Nin_NX_NVN.bphsc.zs");
                            File.Copy(Path.Combine(AppContext.BaseDirectory, "res", "BlankStaticCompoundBody.bphsc.zs"),
                                filePath, overwrite: true);
                        }
                    }

                    /* end Edit menu */
                    ImGui.EndMenu();
                }

                if (ImGui.BeginMenu("Help"))
                {
                    if(ImGui.MenuItem("Keyboard Shortcuts")) 
                        showShortcuts = true;

                    if (ImGui.MenuItem("Reset User Interface"))
                        reloadIni = true;

                    ImGui.EndMenu();
                }
                    /* end entire menu bar */
                    ImGui.EndMainMenuBar();
            }


            if(showShortcuts)
            {
                Shortcuts.Draw(ref showShortcuts);
            }
        }

        
        public async Task RenameLevel()
        {
            var result = await SavePrefabDialog.ShowDialog(mModalHost, "Change Course Slot", "Enter new Course ID");

            if (result.Result == SavePrefabDialog.DialogResult.Yes)
            {
                mSelectedCourseScene.course.SetName(result.PrefabName + "_Course");
                mSelectedCourseScene.course.renameAreaFromMenu();
            }

        }
        public async Task AddArea()
        {
            addNewArea = false;
            mSelectedCourseScene.course.AddArea();
            await mSelectedCourseScene.RebuildAreaData(mGLTaskScheduler, mSelectedCourseScene.course.GetAreas().Last());

        }
        public void Render(GL gl, double delta, ImGuiController controller)
        {
            mGLTaskScheduler.ExecutePending(gl);

            /* keep OpenGLs viewport size in sync with the window's size */
            gl.Viewport(mWindow.FramebufferSize);
            ReloadRomfs(gl);
            gl.ClearColor(.45f, .55f, .60f, 1f);
            gl.Clear((uint)ClearBufferMask.ColorBufferBit);

            ImGui.GetIO().ConfigFlags |= ImGuiConfigFlags.DockingEnable;
            ImGui.DockSpaceOverViewport();


            if (ImGui.GetFrameCount() == 2)
            {
                ImGui.LoadIniSettingsFromDisk("imgui.ini");
                _ = StartupRoutine();
            }


            if (reloadLevel)
            {
                reloadLevel = false;
                reloadAfterAreaReset();
            }
            DrawMainMenu();

            if(addNewArea)
            {
                AddArea();

            }

            if (removeCurrentArea)
            {
                removeArea();
                removeCurrentArea = false;
            }

            CourseScene? courseToClose = null;

            if (!string.IsNullOrEmpty(RomFS.GetRoot()) && !string.IsNullOrEmpty(UserSettings.GetModRomFSPath()))
            {
                if (ImGui.Begin("Viewports", ImGuiWindowFlags.NoNav))
                {
                    if (ImGui.BeginTabBar("Courses"))
                    {
                        foreach (var cs in courseScenes)
                        {
                            var flags = ImGuiTabItemFlags.None;

                            if (cs == csSwitch)
                                flags |= ImGuiTabItemFlags.SetSelected;

                            if (cs.hasUnsavedChanges)
                                flags |= ImGuiTabItemFlags.UnsavedDocument;

                            bool open = true;
                            if (ImGui.BeginTabItem(cs.course.GetName(), ref open, flags))
                            {
                                if (mSelectedCourseScene != cs)
                                    CourseSave.saveStatus = !cs.hasUnsavedChanges;

                                mCurrentCourseName = cs.course.GetName();
                                mSelectedCourseScene = cs;
                                LevelViewport._courseScene = cs;

                                cs.hasUnsavedChanges = !CourseSave.saveStatus;

                                if (UserSettings.GetLatestCourse() != mCurrentCourseName)
                                    UserSettings.AppendRecentCourse(mCurrentCourseName);

                                cs.DrawUI(gl, delta);
                                ImGui.EndTabItem();
                            }

                            if (!open)
                                courseToClose = cs;
                        }
                        ImGui.EndTabBar();
                        csSwitch = null;
                    }
                }
                else
                    mSelectedCourseScene?.DrawUI(gl, delta);

                ImGui.End();
            }

            if (courseToClose != null)
            {
                var cs = courseToClose;
                Task.Run(async () =>
                {
                    if (cs.hasUnsavedChanges)
                    {
                        var result = await CloseConfirmationDialog.ShowDialog(this);
                        if (result != CloseConfirmationDialog.DialogResult.Yes)
                            return;
                    }

                    mGLTaskScheduler.Schedule(gl => closeCourse(cs));
                });
            }

            if (mIsShowPreferenceWindow)
                Preferences.Draw(ref mIsShowPreferenceWindow, mGLTaskScheduler, this);

            mModalHost.DrawHostedModals();

            if (reloadIni)
            {
                ImGui.LoadIniSettingsFromDisk("res/imgui-default.ini");
                reloadIni = false;
            }

            gl.Viewport(mWindow.FramebufferSize);

            /* render our ImGUI controller */
            controller.Render();

        }

        public Task<(bool wasClosed, TResult result)> ShowPopUp<TResult>(IPopupModal<TResult> modal,
            string title,
            ImGuiWindowFlags windowFlags = ImGuiWindowFlags.None,
            Vector2? minWindowSize = null)
        {
            return mModalHost.ShowPopUp(modal, title, windowFlags, minWindowSize);
        }

        public Task WaitTick() => ((IPopupModalHost)mModalHost).WaitTick();

        readonly IWindow mWindow;
        public static string? mCurrentCourseName;
        public static string mCurrentLevelName = "";
        CourseScene? mSelectedCourseScene;
        List<CourseScene> courseScenes = new();
        bool mIsShowPreferenceWindow = false;
        public static float backupSize;
        private bool showShortcuts;
    }
}