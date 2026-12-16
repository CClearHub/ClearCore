using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Interop;
using Microsoft.Win32;

namespace ClearCoreApp
{
    public static class WindowHelper
    {
        [DllImport("dwmapi.dll", PreserveSig = true)]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        private const int DWMWA_USE_IMMERSIVE_DARK_MODE_BEFORE_20H1 = 19;
        private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
        private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        private const int DWMWA_CAPTION_COLOR = 35;
        private const int DWMWA_TEXT_COLOR = 36;

        public static void EnableRoundedCorners(Window win)
        {
            if (win == null) return;
            Action apply = () =>
            {
                try
                {
                    IntPtr hwnd = new WindowInteropHelper(win).Handle;
                    if (hwnd == IntPtr.Zero) return;
                    int pref = 2; // DWMWCP_ROUND
                    DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref pref, sizeof(int));
                }
                catch { }
            };
            if (win.IsLoaded || new WindowInteropHelper(win).Handle != IntPtr.Zero) apply();
            else win.SourceInitialized += (s, e) => apply();
        }

        private static System.Windows.Media.ImageSource _cachedAppIcon;
        public static System.Windows.Media.ImageSource GetAppIcon()
        {
            if (_cachedAppIcon != null) return _cachedAppIcon;
            try
            {
                var asm = System.Reflection.Assembly.GetExecutingAssembly();
                using (var st = asm.GetManifestResourceStream("app_logo.png"))
                {
                    if (st != null)
                    {
                        var bi = new System.Windows.Media.Imaging.BitmapImage();
                        bi.BeginInit();
                        bi.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
                        bi.StreamSource = st;
                        bi.EndInit();
                        bi.Freeze();
                        _cachedAppIcon = bi;
                        return _cachedAppIcon;
                    }
                }
                using (var st = asm.GetManifestResourceStream("app.ico"))
                {
                    if (st != null)
                    {
                        var decoder = new System.Windows.Media.Imaging.IconBitmapDecoder(
                            st,
                            System.Windows.Media.Imaging.BitmapCreateOptions.None,
                            System.Windows.Media.Imaging.BitmapCacheOption.OnLoad);
                        System.Windows.Media.Imaging.BitmapFrame best = null;
                        foreach (var f in decoder.Frames)
                        {
                            if (best == null || f.PixelWidth > best.PixelWidth) best = f;
                        }
                        if (best != null)
                        {
                            _cachedAppIcon = best;
                            return _cachedAppIcon;
                        }
                    }
                }
            }
            catch { }
            return null;
        }

        public static void ApplyAppIcon(Window win)
        {
            if (win == null) return;
            try
            {
                var icon = GetAppIcon();
                if (icon != null) win.Icon = icon;
            }
            catch { }
        }

        public static void ApplyTitleBarTheme(Window win, bool isDark, System.Windows.Media.Color? captionColor = null, System.Windows.Media.Color? textColor = null)
        {
            if (win == null) return;
            ApplyAppIcon(win);
            ApplyControlStyles(win, isDark);
            Action apply = () =>
            {
                try
                {
                    var helper = new WindowInteropHelper(win);
                    IntPtr hwnd = helper.Handle;
                    if (hwnd == IntPtr.Zero) return;

                    int useDarkMode = isDark ? 1 : 0;
                    int hr = DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref useDarkMode, sizeof(int));
                    if (hr != 0)
                    {
                        DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE_BEFORE_20H1, ref useDarkMode, sizeof(int));
                    }

                    if (captionColor.HasValue)
                    {
                        var cc = captionColor.Value;
                        int colRef = (cc.B << 16) | (cc.G << 8) | cc.R;
                        DwmSetWindowAttribute(hwnd, DWMWA_CAPTION_COLOR, ref colRef, sizeof(int));
                    }
                    else if (isDark)
                    {
                        int darkCaption = 0x0017110F;
                        DwmSetWindowAttribute(hwnd, DWMWA_CAPTION_COLOR, ref darkCaption, sizeof(int));
                    }
                    else
                    {
                        int defaultColor = -1;
                        DwmSetWindowAttribute(hwnd, DWMWA_CAPTION_COLOR, ref defaultColor, sizeof(int));
                    }

                    if (textColor.HasValue)
                    {
                        var tc = textColor.Value;
                        int txtRef = (tc.B << 16) | (tc.G << 8) | tc.R;
                        DwmSetWindowAttribute(hwnd, DWMWA_TEXT_COLOR, ref txtRef, sizeof(int));
                    }
                    else
                    {
                        int defaultText = -1;
                        DwmSetWindowAttribute(hwnd, DWMWA_TEXT_COLOR, ref defaultText, sizeof(int));
                    }
                }
                catch { }
            };

            if (win.IsLoaded || new WindowInteropHelper(win).Handle != IntPtr.Zero)
            {
                apply();
            }
            else
            {
                win.SourceInitialized += (s, e) => apply();
            }
        }

        private static ResourceDictionary _darkControlResources;
        private static ResourceDictionary _lightControlResources;

        public class ThemePalette
        {
            public bool IsLight { get; set; }

            public System.Windows.Media.Color WindowBg { get; set; }
            public System.Windows.Media.Color SurfaceBg { get; set; }
            public System.Windows.Media.Color ModalBg { get; set; }
            public System.Windows.Media.Color SidebarBg { get; set; }
            public System.Windows.Media.Color ControlBg { get; set; }
            public System.Windows.Media.Color ControlHoverBg { get; set; }
            public System.Windows.Media.Color Border { get; set; }
            public System.Windows.Media.Color Track { get; set; }
            public System.Windows.Media.Color TooltipBg { get; set; }

            public System.Windows.Media.Color Accent { get; set; }
            public System.Windows.Media.Color AccentHover { get; set; }
            public System.Windows.Media.Color AccentLight { get; set; }
            public System.Windows.Media.Color AccentSoft { get; set; }
            public System.Windows.Media.Color AccentBorder { get; set; }
            public System.Windows.Media.Color AccentOnText { get; set; }

            public System.Windows.Media.Color Text { get; set; }
            public System.Windows.Media.Color SubtleText { get; set; }
            public System.Windows.Media.Color MutedText { get; set; }

            public System.Windows.Media.Color Danger { get; set; }
            public System.Windows.Media.Color DangerHover { get; set; }
            public System.Windows.Media.Color DangerSoft { get; set; }
            public System.Windows.Media.Color DangerBorder { get; set; }
            public System.Windows.Media.Color DangerOnText { get; set; }

            public System.Windows.Media.SolidColorBrush WindowBgBrush { get; set; }
            public System.Windows.Media.SolidColorBrush SurfaceBgBrush { get; set; }
            public System.Windows.Media.SolidColorBrush ModalBgBrush { get; set; }
            public System.Windows.Media.SolidColorBrush SidebarBgBrush { get; set; }
            public System.Windows.Media.SolidColorBrush ControlBgBrush { get; set; }
            public System.Windows.Media.SolidColorBrush ControlHoverBgBrush { get; set; }
            public System.Windows.Media.SolidColorBrush BorderBrush { get; set; }
            public System.Windows.Media.SolidColorBrush TrackBrush { get; set; }
            public System.Windows.Media.SolidColorBrush TooltipBgBrush { get; set; }

            public System.Windows.Media.SolidColorBrush AccentBrush { get; set; }
            public System.Windows.Media.SolidColorBrush AccentHoverBrush { get; set; }
            public System.Windows.Media.SolidColorBrush AccentLightBrush { get; set; }
            public System.Windows.Media.SolidColorBrush AccentSoftBrush { get; set; }
            public System.Windows.Media.SolidColorBrush AccentBorderBrush { get; set; }
            public System.Windows.Media.SolidColorBrush AccentOnTextBrush { get; set; }

            public System.Windows.Media.SolidColorBrush TextBrush { get; set; }
            public System.Windows.Media.SolidColorBrush SubtleTextBrush { get; set; }
            public System.Windows.Media.SolidColorBrush MutedTextBrush { get; set; }

            public System.Windows.Media.SolidColorBrush DangerBrush { get; set; }
            public System.Windows.Media.SolidColorBrush DangerHoverBrush { get; set; }
            public System.Windows.Media.SolidColorBrush DangerSoftBrush { get; set; }
            public System.Windows.Media.SolidColorBrush DangerBorderBrush { get; set; }
            public System.Windows.Media.SolidColorBrush DangerOnTextBrush { get; set; }

            public string GlassStyle { get; set; }
            public double GlassBackdropBlurRadius { get; set; }
            public System.Windows.Thickness GlassBorderThickness { get; set; }
            public System.Windows.Media.Brush GlassSurfaceBrush { get; set; }
            public System.Windows.Media.Brush GlassModalBrush { get; set; }
            public System.Windows.Media.Brush GlassSidebarBrush { get; set; }
            public System.Windows.Media.Brush GlassBorderBrush { get; set; }
        }

        private static double RelativeLuminance(System.Windows.Media.Color c)
        {
            Func<byte, double> lin = b =>
            {
                double s = b / 255.0;
                return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
            };
            return 0.2126 * lin(c.R) + 0.7152 * lin(c.G) + 0.0722 * lin(c.B);
        }

        private static double ContrastRatio(System.Windows.Media.Color a, System.Windows.Media.Color b)
        {
            double l1 = RelativeLuminance(a);
            double l2 = RelativeLuminance(b);
            return (Math.Max(l1, l2) + 0.05) / (Math.Min(l1, l2) + 0.05);
        }

        private static System.Windows.Media.SolidColorBrush MakeFrozenBrush(System.Windows.Media.Color c)
        {
            var b = new System.Windows.Media.SolidColorBrush(c);
            b.Freeze();
            return b;
        }

        public static ThemePalette BuildThemePalette(AppConfig cfg)
        {
            if (cfg == null) cfg = new AppConfig();
            bool isLight = AppearanceHelper.ResolveIsLight(cfg);
            System.Windows.Media.Color accent = AppearanceHelper.ParseHexColor(cfg.accentColor,
                isLight ? System.Windows.Media.Color.FromRgb(79, 70, 229) : System.Windows.Media.Color.FromRgb(129, 140, 248));
            System.Windows.Media.Color bg = AppearanceHelper.ParseHexColor(cfg.backgroundColor,
                isLight ? System.Windows.Media.Color.FromRgb(241, 245, 249) : System.Windows.Media.Color.FromRgb(15, 17, 23));
            System.Windows.Media.Color txt = AppearanceHelper.ParseHexColor(cfg.textColor,
                isLight ? System.Windows.Media.Color.FromRgb(15, 23, 42) : System.Windows.Media.Color.FromRgb(241, 245, 249));

            double cFactor = 0.6 + (cfg.contrast / 100.0) * 1.0;
            double bgLum = RelativeLuminance(bg);
            bool nearWhite = bgLum > 0.85;

            int surfDelta = (int)Math.Round((nearWhite ? -6 : (isLight ? 14 : 12)) * cFactor);
            int modalDelta = (int)Math.Round((nearWhite ? -3 : (isLight ? 12 : 10)) * cFactor);
            int ctrlDelta = (int)Math.Round((nearWhite ? -11 : (isLight ? 10 : 14)) * cFactor);
            int hoverDelta = (int)Math.Round((nearWhite ? -20 : (isLight ? -12 : 24)) * cFactor);
            int brdDelta = (int)Math.Round((isLight ? -30 : 32) * cFactor);
            int trackDelta = (int)Math.Round((isLight ? -24 : 28) * cFactor);
            int tipDelta = nearWhite ? -10 : 14;
            int sideDelta = nearWhite ? -10 : (isLight ? -6 : 6);

            System.Windows.Media.Color surfBase = AppearanceHelper.AdjustColor(bg, surfDelta);
            System.Windows.Media.Color modalBase = AppearanceHelper.AdjustColor(bg, modalDelta);
            System.Windows.Media.Color sideBase = AppearanceHelper.AdjustColor(bg, sideDelta);
            System.Windows.Media.Color brdBase = AppearanceHelper.AdjustColor(bg, brdDelta);

            string gs = string.IsNullOrEmpty(cfg.glassStyle)
                ? (cfg.glassTheme ? "frosted" : "off")
                : cfg.glassStyle.Trim().ToLowerInvariant();
            bool isGlass = gs != "off";

            byte surfA = 255, modalA = 255, sideA = 255, brdA = 255;
            byte accA = 255, accHoverA = 255, accLightA = 255, accBrdA = (byte)(isGlass ? 140 : 165);
            double accTint = 0.0;

            double backdropBlur = 0.0;
            double borderWidth = 1.0;

            if (gs == "transparent")
            {
                surfA = 72; modalA = 112; sideA = 92; brdA = 115; accA = 80; accHoverA = 120; accLightA = 210; accBrdA = 130;
                backdropBlur = 0.0;
            }
            else if (gs == "frosted")
            {
                surfA = 165; modalA = 202; sideA = 182; brdA = 150; accA = 95; accHoverA = 135; accLightA = 215; accBrdA = 140;
                backdropBlur = 8.0;
            }
            else if (gs == "blurred")
            {
                surfA = 118; modalA = 158; sideA = 136; brdA = 135; accA = 90; accHoverA = 130; accLightA = 215; accBrdA = 145;
                backdropBlur = 22.0;
            }
            else if (gs == "liquid")
            {
                surfA = 105; modalA = 148; sideA = 126; brdA = 185; accA = 115; accHoverA = 155; accLightA = 225; accBrdA = 175; accTint = 0.30;
                backdropBlur = 10.0;
                borderWidth = 1.25;
            }
            else if (gs == "liquid3d")
            {
                surfA = 128; modalA = 172; sideA = 148; brdA = 220; accA = 125; accHoverA = 165; accLightA = 235; accBrdA = 200; accTint = 0.45;
                backdropBlur = 14.0;
                borderWidth = 1.8;
            }

            if (accTint > 0.0)
            {
                brdBase = System.Windows.Media.Color.FromRgb(
                    (byte)Math.Round(brdBase.R * (1.0 - accTint) + accent.R * accTint),
                    (byte)Math.Round(brdBase.G * (1.0 - accTint) + accent.G * accTint),
                    (byte)Math.Round(brdBase.B * (1.0 - accTint) + accent.B * accTint));
            }

            System.Windows.Media.Color surfCol = isGlass
                ? System.Windows.Media.Color.FromArgb(surfA, surfBase.R, surfBase.G, surfBase.B) : surfBase;
            System.Windows.Media.Color modalCol = isGlass
                ? System.Windows.Media.Color.FromArgb(modalA, modalBase.R, modalBase.G, modalBase.B) : modalBase;
            System.Windows.Media.Color sideCol = isGlass
                ? System.Windows.Media.Color.FromArgb(sideA, sideBase.R, sideBase.G, sideBase.B) : sideBase;
            System.Windows.Media.Color brdCol = isGlass
                ? System.Windows.Media.Color.FromArgb(brdA, brdBase.R, brdBase.G, brdBase.B) : brdBase;

            System.Windows.Media.Color ctrlCol = AppearanceHelper.AdjustColor(bg, ctrlDelta);
            System.Windows.Media.Color hoverCol = AppearanceHelper.AdjustColor(bg, hoverDelta);
            System.Windows.Media.Color trackCol = AppearanceHelper.AdjustColor(bg, trackDelta);
            System.Windows.Media.Color tipCol = AppearanceHelper.AdjustColor(bg, tipDelta);

            System.Windows.Media.Color accHoverBase = AppearanceHelper.AdjustColor(accent, isLight ? -18 : 22);
            System.Windows.Media.Color accLightBase = AppearanceHelper.AdjustColor(accent, isLight ? -30 : 42);
            System.Windows.Media.Color accCol = isGlass
                ? System.Windows.Media.Color.FromArgb(accA, accent.R, accent.G, accent.B) : accent;
            System.Windows.Media.Color accHover = isGlass
                ? System.Windows.Media.Color.FromArgb(accHoverA, accHoverBase.R, accHoverBase.G, accHoverBase.B) : accHoverBase;
            System.Windows.Media.Color accLight = isGlass
                ? System.Windows.Media.Color.FromArgb(accLightA, accLightBase.R, accLightBase.G, accLightBase.B) : accLightBase;
            System.Windows.Media.Color accSoft = System.Windows.Media.Color.FromArgb(isLight ? (byte)40 : (byte)52, accent.R, accent.G, accent.B);
            System.Windows.Media.Color accBrd = System.Windows.Media.Color.FromArgb(accBrdA, accent.R, accent.G, accent.B);

            double aRatio = accCol.A / 255.0;
            System.Windows.Media.Color effectiveAccent = System.Windows.Media.Color.FromRgb(
                (byte)Math.Round(accCol.R * aRatio + bg.R * (1.0 - aRatio)),
                (byte)Math.Round(accCol.G * aRatio + bg.G * (1.0 - aRatio)),
                (byte)Math.Round(accCol.B * aRatio + bg.B * (1.0 - aRatio)));

            double cTxt = ContrastRatio(txt, effectiveAccent);
            double cBg = ContrastRatio(bg, effectiveAccent);
            System.Windows.Media.Color accentOnText;
            if (RelativeLuminance(accent) > 0.55)
                accentOnText = System.Windows.Media.Color.FromRgb(15, 23, 42);
            else if (Math.Max(cTxt, cBg) >= 3.0)
                accentOnText = cTxt >= cBg ? txt : bg;
            else
                accentOnText = RelativeLuminance(effectiveAccent) > 0.35
                    ? System.Windows.Media.Color.FromRgb(15, 23, 42)
                    : System.Windows.Media.Color.FromRgb(255, 255, 255);

            System.Windows.Media.Color subtleTxt = System.Windows.Media.Color.FromArgb(205, txt.R, txt.G, txt.B);
            System.Windows.Media.Color mutedTxt = System.Windows.Media.Color.FromArgb(150, txt.R, txt.G, txt.B);

            // Immutable 4th color: Red strictly for warnings, errors, destructive actions
            System.Windows.Media.Color danger = System.Windows.Media.Color.FromRgb(239, 68, 68);
            System.Windows.Media.Color dangerHover = System.Windows.Media.Color.FromRgb(220, 38, 38);
            System.Windows.Media.Color dangerSoft = System.Windows.Media.Color.FromArgb(isLight ? (byte)36 : (byte)48, 239, 68, 68);
            System.Windows.Media.Color dangerBorder = System.Windows.Media.Color.FromArgb(145, 239, 68, 68);
            System.Windows.Media.Color dangerOnText = System.Windows.Media.Color.FromRgb(255, 255, 255);

            var surfBrush = MakeFrozenBrush(surfCol);
            var modalBrush = MakeFrozenBrush(modalCol);
            var sideBrush = MakeFrozenBrush(sideCol);
            var brdBrush = MakeFrozenBrush(brdCol);

            System.Windows.Media.Brush glassSurfBrush = surfBrush;
            System.Windows.Media.Brush glassModalBrush = modalBrush;
            System.Windows.Media.Brush glassSideBrush = sideBrush;
            System.Windows.Media.Brush glassBrdBrush = brdBrush;

            if (gs == "frosted")
            {
                glassSurfBrush = MakeFrostedGlassBrush(surfCol, isLight);
                glassModalBrush = MakeFrostedGlassBrush(modalCol, isLight);
                glassSideBrush = MakeFrostedGlassBrush(sideCol, isLight);
            }
            else if (gs == "liquid")
            {
                glassSurfBrush = MakeLiquidGlassBrush(surfCol, accent, isLight, false);
                glassModalBrush = MakeLiquidGlassBrush(modalCol, accent, isLight, false);
                glassSideBrush = MakeLiquidGlassBrush(sideCol, accent, isLight, false);
                glassBrdBrush = MakeSpecularBorderBrush(brdCol, accent, isLight, false);
            }
            else if (gs == "liquid3d")
            {
                glassSurfBrush = MakeLiquidGlassBrush(surfCol, accent, isLight, true);
                glassModalBrush = MakeLiquidGlassBrush(modalCol, accent, isLight, true);
                glassSideBrush = MakeLiquidGlassBrush(sideCol, accent, isLight, true);
                glassBrdBrush = MakeSpecularBorderBrush(brdCol, accent, isLight, true);
            }

            return new ThemePalette
            {
                IsLight = isLight,
                WindowBg = bg,
                SurfaceBg = surfCol,
                ModalBg = modalCol,
                SidebarBg = sideCol,
                ControlBg = ctrlCol,
                ControlHoverBg = hoverCol,
                Border = brdCol,
                Track = trackCol,
                TooltipBg = tipCol,

                Accent = accCol,
                AccentHover = accHover,
                AccentLight = accLight,
                AccentSoft = accSoft,
                AccentBorder = accBrd,
                AccentOnText = accentOnText,

                Text = txt,
                SubtleText = subtleTxt,
                MutedText = mutedTxt,

                Danger = danger,
                DangerHover = dangerHover,
                DangerSoft = dangerSoft,
                DangerBorder = dangerBorder,
                DangerOnText = dangerOnText,

                WindowBgBrush = MakeFrozenBrush(bg),
                SurfaceBgBrush = surfBrush,
                ModalBgBrush = modalBrush,
                SidebarBgBrush = sideBrush,
                ControlBgBrush = MakeFrozenBrush(ctrlCol),
                ControlHoverBgBrush = MakeFrozenBrush(hoverCol),
                BorderBrush = brdBrush,
                TrackBrush = MakeFrozenBrush(trackCol),
                TooltipBgBrush = MakeFrozenBrush(tipCol),

                AccentBrush = MakeFrozenBrush(accent),
                AccentHoverBrush = MakeFrozenBrush(accHover),
                AccentLightBrush = MakeFrozenBrush(accLight),
                AccentSoftBrush = MakeFrozenBrush(accSoft),
                AccentBorderBrush = MakeFrozenBrush(accBrd),
                AccentOnTextBrush = MakeFrozenBrush(accentOnText),

                TextBrush = MakeFrozenBrush(txt),
                SubtleTextBrush = MakeFrozenBrush(subtleTxt),
                MutedTextBrush = MakeFrozenBrush(mutedTxt),

                DangerBrush = MakeFrozenBrush(danger),
                DangerHoverBrush = MakeFrozenBrush(dangerHover),
                DangerSoftBrush = MakeFrozenBrush(dangerSoft),
                DangerBorderBrush = MakeFrozenBrush(dangerBorder),
                DangerOnTextBrush = MakeFrozenBrush(dangerOnText),

                GlassStyle = gs,
                GlassBackdropBlurRadius = backdropBlur,
                GlassBorderThickness = new System.Windows.Thickness(borderWidth),
                GlassSurfaceBrush = glassSurfBrush,
                GlassModalBrush = glassModalBrush,
                GlassSidebarBrush = glassSideBrush,
                GlassBorderBrush = glassBrdBrush
            };
        }

        private static System.Windows.Media.LinearGradientBrush MakeFrostedGlassBrush(System.Windows.Media.Color baseCol, bool isLight)
        {
            byte sheenA = (byte)Math.Min(255, baseCol.A + (isLight ? 35 : 26));
            var topCol = System.Windows.Media.Color.FromArgb(
                sheenA,
                (byte)Math.Min(255, baseCol.R + (isLight ? 12 : 22)),
                (byte)Math.Min(255, baseCol.G + (isLight ? 12 : 24)),
                (byte)Math.Min(255, baseCol.B + (isLight ? 14 : 28)));
            var b = new System.Windows.Media.LinearGradientBrush
            {
                StartPoint = new System.Windows.Point(0, 0),
                EndPoint = new System.Windows.Point(1, 1)
            };
            b.GradientStops.Add(new System.Windows.Media.GradientStop(topCol, 0.0));
            b.GradientStops.Add(new System.Windows.Media.GradientStop(baseCol, 1.0));
            b.Freeze();
            return b;
        }

        private static System.Windows.Media.LinearGradientBrush MakeLiquidGlassBrush(
            System.Windows.Media.Color baseCol,
            System.Windows.Media.Color accent,
            bool isLight,
            bool is3D)
        {
            byte topHighlightA = (byte)Math.Min(255, baseCol.A + (is3D ? 48 : 34));
            var highlightCol = System.Windows.Media.Color.FromArgb(
                topHighlightA,
                (byte)Math.Min(255, baseCol.R + (isLight ? 24 : 46)),
                (byte)Math.Min(255, baseCol.G + (isLight ? 24 : 48)),
                (byte)Math.Min(255, baseCol.B + (isLight ? 26 : 54)));

            var midCol = System.Windows.Media.Color.FromArgb(
                baseCol.A,
                (byte)Math.Round(baseCol.R * 0.90 + accent.R * 0.10),
                (byte)Math.Round(baseCol.G * 0.90 + accent.G * 0.10),
                (byte)Math.Round(baseCol.B * 0.90 + accent.B * 0.10));

            var bottomCol = is3D
                ? System.Windows.Media.Color.FromArgb(
                    (byte)Math.Min(255, baseCol.A + 32),
                    (byte)Math.Max(0, baseCol.R - (isLight ? 14 : 8)),
                    (byte)Math.Max(0, baseCol.G - (isLight ? 14 : 8)),
                    (byte)Math.Max(0, baseCol.B - (isLight ? 12 : 6)))
                : System.Windows.Media.Color.FromArgb(
                    (byte)Math.Min(255, baseCol.A + 16),
                    (byte)Math.Min(255, baseCol.R + 14),
                    (byte)Math.Min(255, baseCol.G + 14),
                    (byte)Math.Min(255, baseCol.B + 18));

            var b = new System.Windows.Media.LinearGradientBrush
            {
                StartPoint = new System.Windows.Point(0, 0),
                EndPoint = new System.Windows.Point(1, 1)
            };
            b.GradientStops.Add(new System.Windows.Media.GradientStop(highlightCol, 0.0));
            b.GradientStops.Add(new System.Windows.Media.GradientStop(midCol, 0.42));
            if (is3D)
                b.GradientStops.Add(new System.Windows.Media.GradientStop(baseCol, 0.72));
            b.GradientStops.Add(new System.Windows.Media.GradientStop(bottomCol, 1.0));
            b.Freeze();
            return b;
        }

        private static System.Windows.Media.LinearGradientBrush MakeSpecularBorderBrush(
            System.Windows.Media.Color brdCol,
            System.Windows.Media.Color accent,
            bool isLight,
            bool is3D)
        {
            var topRim = System.Windows.Media.Color.FromArgb(
                (byte)(is3D ? 235 : 195),
                255,
                255,
                255);
            var midRim = System.Windows.Media.Color.FromArgb(
                (byte)(is3D ? 46 : 60),
                brdCol.R,
                brdCol.G,
                brdCol.B);
            var bottomRim = is3D
                ? System.Windows.Media.Color.FromArgb(165, (byte)(accent.R / 2 + 40), (byte)(accent.G / 2 + 40), (byte)(accent.B / 2 + 50))
                : System.Windows.Media.Color.FromArgb(125, accent.R, accent.G, accent.B);

            var b = new System.Windows.Media.LinearGradientBrush
            {
                StartPoint = new System.Windows.Point(0, 0),
                EndPoint = new System.Windows.Point(1, 1)
            };
            b.GradientStops.Add(new System.Windows.Media.GradientStop(topRim, 0.0));
            b.GradientStops.Add(new System.Windows.Media.GradientStop(midRim, 0.48));
            b.GradientStops.Add(new System.Windows.Media.GradientStop(bottomRim, 1.0));
            b.Freeze();
            return b;
        }

        public static ThemePalette UpdateDynamicThemeResources(Window win, AppConfig cfg)
        {
            var p = BuildThemePalette(cfg);
            if (win == null) return p;
            try
            {
                win.Resources["WindowBgBrush"] = p.WindowBgBrush;
                win.Resources["SurfaceBgBrush"] = p.SurfaceBgBrush;
                win.Resources["ModalBgBrush"] = p.ModalBgBrush;
                win.Resources["SidebarBgBrush"] = p.SidebarBgBrush;
                win.Resources["ControlBgBrush"] = p.ControlBgBrush;
                win.Resources["ControlHoverBgBrush"] = p.ControlHoverBgBrush;
                win.Resources["BorderBrush"] = p.BorderBrush;
                win.Resources["TrackBrush"] = p.TrackBrush;
                win.Resources["TooltipBgBrush"] = p.TooltipBgBrush;

                win.Resources["AccentBrush"] = p.AccentBrush;
                win.Resources["AccentHoverBrush"] = p.AccentHoverBrush;
                win.Resources["AccentLightBrush"] = p.AccentLightBrush;
                win.Resources["AccentSoftBrush"] = p.AccentSoftBrush;
                win.Resources["AccentBorderBrush"] = p.AccentBorderBrush;
                win.Resources["AccentOnTextBrush"] = p.AccentOnTextBrush;

                win.Resources["TextBrush"] = p.TextBrush;
                win.Resources["SubtleTextBrush"] = p.SubtleTextBrush;
                win.Resources["MutedTextBrush"] = p.MutedTextBrush;

                win.Resources["DangerBrush"] = p.DangerBrush;
                win.Resources["DangerHoverBrush"] = p.DangerHoverBrush;
                win.Resources["DangerSoftBrush"] = p.DangerSoftBrush;
                win.Resources["DangerBorderBrush"] = p.DangerBorderBrush;
                win.Resources["DangerOnTextBrush"] = p.DangerOnTextBrush;
            }
            catch { }
            return p;
        }

        public static ThemePalette ApplyWindowTheme(Window win, AppConfig cfg)
        {
            var p = UpdateDynamicThemeResources(win, cfg);
            if (win != null)
            {
                win.Background = p.WindowBgBrush;
                win.Foreground = p.TextBrush;
                ApplyTitleBarTheme(win, !p.IsLight, p.WindowBg, p.Text);
            }
            return p;
        }

        public static System.Windows.Controls.Border WrapAsGlassModal(Window win, UIElement bodyContent, string title, string subtitle, ThemePalette pal, Action onClose = null)
        {
            if (win.Owner == null && Application.Current != null && Application.Current.MainWindow != null &&
                Application.Current.MainWindow != win && Application.Current.MainWindow.IsLoaded)
            {
                win.Owner = Application.Current.MainWindow;
            }
            win.WindowStartupLocation = win.Owner != null ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen;
            win.WindowStyle = WindowStyle.None;
            win.AllowsTransparency = true;
            win.Background = System.Windows.Media.Brushes.Transparent;
            win.ResizeMode = ResizeMode.NoResize;
            win.ShowInTaskbar = false;

            var card = new System.Windows.Controls.Border
            {
                CornerRadius = new CornerRadius(18),
                BorderThickness = new Thickness(1),
                Background = pal.ModalBgBrush,
                BorderBrush = pal.BorderBrush,
                Margin = new Thickness(18),
                Effect = new System.Windows.Media.Effects.DropShadowEffect
                {
                    Color = System.Windows.Media.Colors.Black,
                    BlurRadius = 24,
                    ShadowDepth = 4,
                    Opacity = 0.5
                }
            };

            var outer = new System.Windows.Controls.Grid();
            outer.RowDefinitions.Add(new System.Windows.Controls.RowDefinition { Height = GridLength.Auto });
            outer.RowDefinitions.Add(new System.Windows.Controls.RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            var header = new System.Windows.Controls.Grid
            {
                Background = System.Windows.Media.Brushes.Transparent,
                Margin = new Thickness(26, 20, 20, 10)
            };
            header.ColumnDefinitions.Add(new System.Windows.Controls.ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new System.Windows.Controls.ColumnDefinition { Width = GridLength.Auto });
            header.MouseLeftButtonDown += (s, e) =>
            {
                if (e.ButtonState == System.Windows.Input.MouseButtonState.Pressed)
                {
                    try { win.DragMove(); } catch { }
                }
            };

            var titleStack = new System.Windows.Controls.StackPanel { Orientation = System.Windows.Controls.Orientation.Vertical };
            titleStack.Children.Add(new System.Windows.Controls.TextBlock
            {
                Text = title ?? "",
                FontSize = 18.5,
                FontWeight = FontWeights.Bold,
                Foreground = pal.TextBrush,
                TextWrapping = TextWrapping.Wrap
            });
            if (!string.IsNullOrEmpty(subtitle))
            {
                titleStack.Children.Add(new System.Windows.Controls.TextBlock
                {
                    Text = subtitle,
                    FontSize = 12.5,
                    Foreground = pal.MutedTextBrush,
                    Margin = new Thickness(0, 3, 0, 0),
                    TextWrapping = TextWrapping.Wrap
                });
            }
            System.Windows.Controls.Grid.SetColumn(titleStack, 0);
            header.Children.Add(titleStack);

            var btnClose = new System.Windows.Controls.Button
            {
                Width = 34,
                Height = 34,
                Background = System.Windows.Media.Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Cursor = System.Windows.Input.Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Top,
                FocusVisualStyle = null,
                ToolTip = I18n.CurrentLanguage == "en" ? "Close (Esc)" : "Закрыть (Esc)"
            };
            var tpl = new System.Windows.Controls.ControlTemplate(typeof(System.Windows.Controls.Button));
            var bd = new FrameworkElementFactory(typeof(System.Windows.Controls.Border));
            bd.SetValue(System.Windows.Controls.Border.BackgroundProperty, new TemplateBindingExtension(System.Windows.Controls.Button.BackgroundProperty));
            bd.SetValue(System.Windows.Controls.Border.CornerRadiusProperty, new CornerRadius(17));
            var xPath = new FrameworkElementFactory(typeof(System.Windows.Shapes.Path));
            xPath.SetValue(System.Windows.Shapes.Path.DataProperty, System.Windows.Media.Geometry.Parse("M0,0 L10,10 M10,0 L0,10"));
            xPath.SetValue(System.Windows.Shapes.Path.StrokeProperty, pal.MutedTextBrush);
            xPath.SetValue(System.Windows.Shapes.Path.StrokeThicknessProperty, 1.4);
            xPath.SetValue(System.Windows.Shapes.Path.WidthProperty, 11.0);
            xPath.SetValue(System.Windows.Shapes.Path.HeightProperty, 11.0);
            xPath.SetValue(System.Windows.Shapes.Path.StretchProperty, System.Windows.Media.Stretch.Uniform);
            bd.AppendChild(xPath);
            tpl.VisualTree = bd;
            btnClose.Template = tpl;
            btnClose.MouseEnter += (s, e) => btnClose.Background = pal.ControlHoverBgBrush;
            btnClose.MouseLeave += (s, e) => btnClose.Background = System.Windows.Media.Brushes.Transparent;
            Action closeAction = onClose ?? (() => { try { win.Close(); } catch { } });
            btnClose.Click += (s, e) => closeAction();

            System.Windows.Controls.Grid.SetColumn(btnClose, 1);
            header.Children.Add(btnClose);

            System.Windows.Controls.Grid.SetRow(header, 0);
            outer.Children.Add(header);

            System.Windows.Controls.Grid.SetRow(bodyContent, 1);
            outer.Children.Add(bodyContent);

            card.Child = outer;
            win.PreviewKeyDown += (s, e) =>
            {
                if (e.Key == System.Windows.Input.Key.Escape)
                {
                    closeAction();
                    e.Handled = true;
                }
            };
            win.Content = card;
            win.Loaded += (s, e) => CenterInsideOwner(win);
            bool renderedOnce = false;
            win.ContentRendered += (s, e) =>
            {
                if (renderedOnce) return;
                renderedOnce = true;
                CenterInsideOwner(win);
            };
            return card;
        }

        private static void CenterInsideOwner(Window win)
        {
            if (win == null) return;
            var owner = win.Owner;
            if (owner == null || !owner.IsLoaded || !owner.IsVisible) return;
            try
            {
                double ownerW = owner.ActualWidth > 0 ? owner.ActualWidth : owner.Width;
                double ownerH = owner.ActualHeight > 0 ? owner.ActualHeight : owner.Height;
                double ownerLeft = owner.Left;
                double ownerTop = owner.Top;

                try
                {
                    var topLeftPx = owner.PointToScreen(new System.Windows.Point(0, 0));
                    var src = PresentationSource.FromVisual(owner);
                    if (src != null && src.CompositionTarget != null)
                    {
                        var dipPt = src.CompositionTarget.TransformFromDevice.Transform(topLeftPx);
                        ownerLeft = dipPt.X;
                        ownerTop = dipPt.Y;
                    }
                    else
                    {
                        ownerLeft = topLeftPx.X;
                        ownerTop = topLeftPx.Y;
                    }
                }
                catch { }

                double dlgW = win.ActualWidth > 0 ? win.ActualWidth : win.Width;
                double dlgH = win.ActualHeight > 0 ? win.ActualHeight : win.Height;
                if (double.IsNaN(dlgW) || dlgW <= 0 || double.IsNaN(dlgH) || dlgH <= 0) return;

                double targetLeft = ownerLeft + (ownerW - dlgW) / 2.0;
                double targetTop = ownerTop + (ownerH - dlgH) / 2.0;

                double maxLeft = ownerLeft + Math.Max(0.0, ownerW - dlgW);
                double maxTop = ownerTop + Math.Max(0.0, ownerH - dlgH);
                if (targetLeft < ownerLeft) targetLeft = ownerLeft;
                if (targetLeft > maxLeft) targetLeft = maxLeft;
                if (targetTop < ownerTop) targetTop = ownerTop;
                if (targetTop > maxTop) targetTop = maxTop;

                win.Left = targetLeft;
                win.Top = targetTop;
            }
            catch { }
        }

        public static void RoundButton(System.Windows.Controls.Button btn, double radius = 16)
        {
            if (btn == null) return;
            var tpl = new System.Windows.Controls.ControlTemplate(typeof(System.Windows.Controls.Button));
            var bd = new FrameworkElementFactory(typeof(System.Windows.Controls.Border));
            bd.SetValue(System.Windows.Controls.Border.CornerRadiusProperty, new CornerRadius(radius));
            bd.SetValue(System.Windows.Controls.Border.BackgroundProperty, new TemplateBindingExtension(System.Windows.Controls.Button.BackgroundProperty));
            bd.SetValue(System.Windows.Controls.Border.BorderBrushProperty, new TemplateBindingExtension(System.Windows.Controls.Button.BorderBrushProperty));
            bd.SetValue(System.Windows.Controls.Border.BorderThicknessProperty, new TemplateBindingExtension(System.Windows.Controls.Button.BorderThicknessProperty));
            bd.SetValue(System.Windows.Controls.Border.PaddingProperty, new TemplateBindingExtension(System.Windows.Controls.Button.PaddingProperty));
            var cp = new FrameworkElementFactory(typeof(System.Windows.Controls.ContentPresenter));
            cp.SetValue(System.Windows.Controls.ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(System.Windows.Controls.ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            bd.AppendChild(cp);
            tpl.VisualTree = bd;
            btn.Template = tpl;
        }

        public static void ApplyControlStyles(Window win, bool isDark)
        {
            if (win == null) return;
            try
            {
                if (isDark)
                {
                    if (_lightControlResources != null && win.Resources.MergedDictionaries.Contains(_lightControlResources))
                    {
                        win.Resources.MergedDictionaries.Remove(_lightControlResources);
                    }
                    if (_darkControlResources == null)
                    {
                        string xaml = @"
<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
                    xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
    <Style TargetType='{x:Type ToolTip}'>
        <Setter Property='HasDropShadow' Value='False'/>
        <Setter Property='Background' Value='Transparent'/>
        <Setter Property='BorderThickness' Value='0'/>
        <Setter Property='Padding' Value='14,9'/>
        <Setter Property='MaxWidth' Value='320'/>
        <Setter Property='FontFamily' Value='Segoe UI Variable Text, Segoe UI, sans-serif'/>
        <Setter Property='FontSize' Value='13.5'/>
        <Setter Property='FontWeight' Value='Medium'/>
        <Setter Property='Foreground' Value='{DynamicResource TextBrush}'/>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='{x:Type ToolTip}'>
                    <Border Background='{DynamicResource TooltipBgBrush}' BorderBrush='{DynamicResource BorderBrush}' BorderThickness='1' CornerRadius='10' Padding='{TemplateBinding Padding}' Margin='6'>
                        <Border.Effect>
                            <DropShadowEffect BlurRadius='14' ShadowDepth='3' Opacity='0.48' Color='#000000'/>
                        </Border.Effect>
                        <ContentPresenter>
                            <ContentPresenter.Resources>
                                <Style TargetType='{x:Type TextBlock}'>
                                    <Setter Property='TextWrapping' Value='Wrap'/>
                                    <Setter Property='LineHeight' Value='19'/>
                                </Style>
                            </ContentPresenter.Resources>
                        </ContentPresenter>
                    </Border>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>
    <Style TargetType='{x:Type TextBox}'>
        <Setter Property='Background' Value='{DynamicResource ControlBgBrush}'/>
        <Setter Property='Foreground' Value='{DynamicResource TextBrush}'/>
        <Setter Property='CaretBrush' Value='{DynamicResource AccentBrush}'/>
        <Setter Property='SelectionBrush' Value='{DynamicResource AccentBrush}'/>
        <Setter Property='BorderBrush' Value='{DynamicResource BorderBrush}'/>
        <Setter Property='BorderThickness' Value='1'/>
        <Setter Property='Padding' Value='12,8'/>
        <Setter Property='FontFamily' Value='Segoe UI Variable Text, Segoe UI, sans-serif'/>
        <Setter Property='FontSize' Value='13.5'/>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='{x:Type TextBox}'>
                    <Border x:Name='TbBorder'
                            Background='{TemplateBinding Background}'
                            BorderBrush='{TemplateBinding BorderBrush}'
                            BorderThickness='{TemplateBinding BorderThickness}'
                            CornerRadius='10'
                            Padding='{TemplateBinding Padding}'>
                        <ScrollViewer x:Name='PART_ContentHost' Focusable='False' HorizontalScrollBarVisibility='Hidden' VerticalScrollBarVisibility='Auto'/>
                    </Border>
                    <ControlTemplate.Triggers>
                        <Trigger Property='IsMouseOver' Value='True'>
                            <Setter TargetName='TbBorder' Property='BorderBrush' Value='{DynamicResource AccentLightBrush}'/>
                        </Trigger>
                        <Trigger Property='IsKeyboardFocused' Value='True'>
                            <Setter TargetName='TbBorder' Property='BorderBrush' Value='{DynamicResource AccentBrush}'/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>
    <Style TargetType='{x:Type CheckBox}'>
        <Setter Property='Foreground' Value='{DynamicResource TextBrush}'/>
        <Setter Property='FontFamily' Value='Segoe UI Variable Text, Segoe UI, sans-serif'/>
        <Setter Property='FontSize' Value='13.5'/>
        <Setter Property='Cursor' Value='Hand'/>
        <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='{x:Type CheckBox}'>
                    <StackPanel Orientation='Horizontal' Background='Transparent'>
                        <Border x:Name='ChkBox' Width='18' Height='18' CornerRadius='5' Background='{DynamicResource ControlBgBrush}' BorderBrush='{DynamicResource BorderBrush}' BorderThickness='1.5' VerticalAlignment='Center'>
                            <Path x:Name='ChkMark' Data='M3.5,8.5 L7,12 L13.5,4.5' Stroke='{DynamicResource AccentOnTextBrush}' StrokeThickness='2' StrokeStartLineCap='Round' StrokeEndLineCap='Round' StrokeLineJoin='Round' Visibility='Collapsed'/>
                        </Border>
                        <ContentPresenter Margin='9,0,0,0' VerticalAlignment='Center' RecognizesAccessKey='True'/>
                    </StackPanel>
                    <ControlTemplate.Triggers>
                        <Trigger Property='IsChecked' Value='True'>
                            <Setter TargetName='ChkBox' Property='Background' Value='{DynamicResource AccentBrush}'/>
                            <Setter TargetName='ChkBox' Property='BorderBrush' Value='{DynamicResource AccentBrush}'/>
                            <Setter TargetName='ChkMark' Property='Visibility' Value='Visible'/>
                        </Trigger>
                        <Trigger Property='IsMouseOver' Value='True'>
                            <Setter TargetName='ChkBox' Property='BorderBrush' Value='{DynamicResource AccentLightBrush}'/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>
    <Style TargetType='{x:Type Button}'>
        <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
        <Setter Property='FontFamily' Value='Segoe UI Variable Text, Segoe UI, sans-serif'/>
    </Style>
    <Style TargetType='{x:Type ComboBoxItem}'>
        <Setter Property='Foreground' Value='{DynamicResource TextBrush}'/>
        <Setter Property='Background' Value='{DynamicResource ControlBgBrush}'/>
        <Setter Property='Padding' Value='10,7'/>
        <Setter Property='BorderThickness' Value='0'/>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='{x:Type ComboBoxItem}'>
                    <Border x:Name='ItemBorder' Background='{TemplateBinding Background}' Padding='{TemplateBinding Padding}' CornerRadius='6' Margin='2,1'>
                        <ContentPresenter />
                    </Border>
                    <ControlTemplate.Triggers>
                        <Trigger Property='IsHighlighted' Value='True'>
                            <Setter TargetName='ItemBorder' Property='Background' Value='{DynamicResource AccentSoftBrush}'/>
                            <Setter Property='Foreground' Value='{DynamicResource TextBrush}'/>
                        </Trigger>
                        <Trigger Property='IsSelected' Value='True'>
                            <Setter TargetName='ItemBorder' Property='Background' Value='{DynamicResource AccentBrush}'/>
                            <Setter Property='Foreground' Value='{DynamicResource AccentOnTextBrush}'/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <ControlTemplate x:Key='DarkComboBoxTemplate' TargetType='{x:Type ComboBox}'>
        <Grid>
            <ToggleButton x:Name='ToggleButton'
                          Focusable='false'
                          IsChecked='{Binding IsDropDownOpen, Mode=TwoWay, RelativeSource={RelativeSource TemplatedParent}}'
                          ClickMode='Press'>
                <ToggleButton.Template>
                    <ControlTemplate TargetType='{x:Type ToggleButton}'>
                        <Border x:Name='BtnBorder' Background='{DynamicResource ControlBgBrush}' BorderBrush='{DynamicResource BorderBrush}' BorderThickness='1' CornerRadius='10' Padding='12,7'>
                            <Grid>
                                <Grid.ColumnDefinitions>
                                    <ColumnDefinition Width='*'/>
                                    <ColumnDefinition Width='20'/>
                                </Grid.ColumnDefinitions>
                                <Path x:Name='Arrow' Grid.Column='1' HorizontalAlignment='Center' VerticalAlignment='Center'
                                      Data='M 0 0 L 4 4 L 8 0 Z' Fill='{DynamicResource MutedTextBrush}'/>
                            </Grid>
                        </Border>
                        <ControlTemplate.Triggers>
                            <Trigger Property='IsMouseOver' Value='true'>
                                <Setter TargetName='BtnBorder' Property='BorderBrush' Value='{DynamicResource AccentBrush}'/>
                                <Setter TargetName='Arrow' Property='Fill' Value='{DynamicResource AccentBrush}'/>
                            </Trigger>
                            <Trigger Property='IsChecked' Value='true'>
                                <Setter TargetName='BtnBorder' Property='BorderBrush' Value='{DynamicResource AccentBrush}'/>
                                <Setter TargetName='Arrow' Property='Fill' Value='{DynamicResource AccentBrush}'/>
                            </Trigger>
                        </ControlTemplate.Triggers>
                    </ControlTemplate>
                </ToggleButton.Template>
            </ToggleButton>
            
            <ContentPresenter x:Name='ContentSite'
                              IsHitTestVisible='False'
                              Content='{TemplateBinding SelectionBoxItem}'
                              ContentTemplate='{TemplateBinding SelectionBoxItemTemplate}'
                              ContentTemplateSelector='{TemplateBinding ItemTemplateSelector}'
                              Margin='12,0,28,0'
                              VerticalAlignment='Center'
                              HorizontalAlignment='Left'>
                <ContentPresenter.Resources>
                    <Style TargetType='{x:Type TextBlock}'>
                        <Setter Property='Foreground' Value='{DynamicResource TextBrush}'/>
                        <Setter Property='FontSize' Value='13.5'/>
                    </Style>
                </ContentPresenter.Resources>
            </ContentPresenter>

            <Popup x:Name='Popup'
                   Placement='Bottom'
                   IsOpen='{TemplateBinding IsDropDownOpen}'
                   AllowsTransparency='True'
                   Focusable='False'
                   PopupAnimation='Slide'>
                <Grid x:Name='DropDown'
                      SnapsToDevicePixels='True'
                      MinWidth='{TemplateBinding ActualWidth}'
                      MaxHeight='{TemplateBinding MaxDropDownHeight}'>
                    <Border x:Name='DropDownBorder'
                            Background='{DynamicResource ControlBgBrush}'
                            BorderBrush='{DynamicResource BorderBrush}'
                            BorderThickness='1'
                            CornerRadius='12'
                            Margin='0,4,0,2'
                            Padding='4'>
                        <Border.Effect>
                            <DropShadowEffect BlurRadius='10' ShadowDepth='3' Opacity='0.4' Color='#000000'/>
                        </Border.Effect>
                        <ScrollViewer SnapsToDevicePixels='True'>
                            <StackPanel IsItemsHost='True' KeyboardNavigation.DirectionalNavigation='Contained'/>
                        </ScrollViewer>
                    </Border>
                </Grid>
            </Popup>
        </Grid>
    </ControlTemplate>

    <Style TargetType='{x:Type ComboBox}'>
        <Setter Property='Foreground' Value='{DynamicResource TextBrush}'/>
        <Setter Property='Background' Value='{DynamicResource ControlBgBrush}'/>
        <Setter Property='BorderBrush' Value='{DynamicResource BorderBrush}'/>
        <Setter Property='BorderThickness' Value='1'/>
        <Setter Property='Height' Value='38'/>
        <Setter Property='FontFamily' Value='Segoe UI Variable Text, Segoe UI, sans-serif'/>
        <Setter Property='FontSize' Value='13.5'/>
        <Setter Property='Template' Value='{StaticResource DarkComboBoxTemplate}'/>
    </Style>

    <Style TargetType='{x:Type ScrollBar}'>
        <Setter Property='Width' Value='8'/>
        <Setter Property='Background' Value='Transparent'/>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='{x:Type ScrollBar}'>
                    <Grid Background='Transparent'>
                        <Track x:Name='PART_Track' IsDirectionReversed='true'>
                            <Track.Thumb>
                                <Thumb>
                                    <Thumb.Template>
                                        <ControlTemplate TargetType='{x:Type Thumb}'>
                                            <Border CornerRadius='4' Background='{DynamicResource TrackBrush}' Margin='1,0,1,0'/>
                                        </ControlTemplate>
                                    </Thumb.Template>
                                </Thumb>
                            </Track.Thumb>
                        </Track>
                    </Grid>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>
</ResourceDictionary>";
                        _darkControlResources = (ResourceDictionary)System.Windows.Markup.XamlReader.Parse(xaml);
                    }

                    if (!win.Resources.MergedDictionaries.Contains(_darkControlResources))
                    {
                        win.Resources.MergedDictionaries.Add(_darkControlResources);
                    }
                }
                else
                {
                    if (_darkControlResources != null && win.Resources.MergedDictionaries.Contains(_darkControlResources))
                    {
                        win.Resources.MergedDictionaries.Remove(_darkControlResources);
                    }
                    if (_lightControlResources == null)
                    {
                        string lightXaml = @"
<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
                    xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
    <Style TargetType='{x:Type ToolTip}'>
        <Setter Property='HasDropShadow' Value='False'/>
        <Setter Property='Background' Value='Transparent'/>
        <Setter Property='BorderThickness' Value='0'/>
        <Setter Property='Padding' Value='14,9'/>
        <Setter Property='MaxWidth' Value='320'/>
        <Setter Property='FontFamily' Value='Segoe UI Variable Text, Segoe UI, sans-serif'/>
        <Setter Property='FontSize' Value='13.5'/>
        <Setter Property='FontWeight' Value='Medium'/>
        <Setter Property='Foreground' Value='{DynamicResource TextBrush}'/>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='{x:Type ToolTip}'>
                    <Border Background='{DynamicResource TooltipBgBrush}' BorderBrush='{DynamicResource BorderBrush}' BorderThickness='1' CornerRadius='10' Padding='{TemplateBinding Padding}' Margin='6'>
                        <Border.Effect>
                            <DropShadowEffect BlurRadius='14' ShadowDepth='3' Opacity='0.18' Color='#000000'/>
                        </Border.Effect>
                        <ContentPresenter>
                            <ContentPresenter.Resources>
                                <Style TargetType='{x:Type TextBlock}'>
                                    <Setter Property='TextWrapping' Value='Wrap'/>
                                    <Setter Property='LineHeight' Value='19'/>
                                </Style>
                            </ContentPresenter.Resources>
                        </ContentPresenter>
                    </Border>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>
    <Style TargetType='{x:Type TextBox}'>
        <Setter Property='Background' Value='{DynamicResource ControlBgBrush}'/>
        <Setter Property='Foreground' Value='{DynamicResource TextBrush}'/>
        <Setter Property='CaretBrush' Value='{DynamicResource AccentBrush}'/>
        <Setter Property='SelectionBrush' Value='{DynamicResource AccentBrush}'/>
        <Setter Property='BorderBrush' Value='{DynamicResource BorderBrush}'/>
        <Setter Property='BorderThickness' Value='1'/>
        <Setter Property='Padding' Value='12,8'/>
        <Setter Property='FontFamily' Value='Segoe UI Variable Text, Segoe UI, sans-serif'/>
        <Setter Property='FontSize' Value='13.5'/>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='{x:Type TextBox}'>
                    <Border x:Name='TbBorder'
                            Background='{TemplateBinding Background}'
                            BorderBrush='{TemplateBinding BorderBrush}'
                            BorderThickness='{TemplateBinding BorderThickness}'
                            CornerRadius='10'
                            Padding='{TemplateBinding Padding}'>
                        <ScrollViewer x:Name='PART_ContentHost' Focusable='False' HorizontalScrollBarVisibility='Hidden' VerticalScrollBarVisibility='Auto'/>
                    </Border>
                    <ControlTemplate.Triggers>
                        <Trigger Property='IsMouseOver' Value='True'>
                            <Setter TargetName='TbBorder' Property='BorderBrush' Value='{DynamicResource AccentLightBrush}'/>
                        </Trigger>
                        <Trigger Property='IsKeyboardFocused' Value='True'>
                            <Setter TargetName='TbBorder' Property='BorderBrush' Value='{DynamicResource AccentBrush}'/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>
    <Style TargetType='{x:Type CheckBox}'>
        <Setter Property='Foreground' Value='{DynamicResource TextBrush}'/>
        <Setter Property='FontFamily' Value='Segoe UI Variable Text, Segoe UI, sans-serif'/>
        <Setter Property='FontSize' Value='13.5'/>
        <Setter Property='Cursor' Value='Hand'/>
        <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='{x:Type CheckBox}'>
                    <StackPanel Orientation='Horizontal' Background='Transparent'>
                        <Border x:Name='ChkBox' Width='18' Height='18' CornerRadius='5' Background='{DynamicResource ControlBgBrush}' BorderBrush='{DynamicResource BorderBrush}' BorderThickness='1.5' VerticalAlignment='Center'>
                            <Path x:Name='ChkMark' Data='M3.5,8.5 L7,12 L13.5,4.5' Stroke='{DynamicResource AccentOnTextBrush}' StrokeThickness='2' StrokeStartLineCap='Round' StrokeEndLineCap='Round' StrokeLineJoin='Round' Visibility='Collapsed'/>
                        </Border>
                        <ContentPresenter Margin='9,0,0,0' VerticalAlignment='Center' RecognizesAccessKey='True'/>
                    </StackPanel>
                    <ControlTemplate.Triggers>
                        <Trigger Property='IsChecked' Value='True'>
                            <Setter TargetName='ChkBox' Property='Background' Value='{DynamicResource AccentBrush}'/>
                            <Setter TargetName='ChkBox' Property='BorderBrush' Value='{DynamicResource AccentBrush}'/>
                            <Setter TargetName='ChkMark' Property='Visibility' Value='Visible'/>
                        </Trigger>
                        <Trigger Property='IsMouseOver' Value='True'>
                            <Setter TargetName='ChkBox' Property='BorderBrush' Value='{DynamicResource AccentLightBrush}'/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>
    <Style TargetType='{x:Type Button}'>
        <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
        <Setter Property='FontFamily' Value='Segoe UI Variable Text, Segoe UI, sans-serif'/>
    </Style>
    <Style TargetType='{x:Type ComboBoxItem}'>
        <Setter Property='Foreground' Value='{DynamicResource TextBrush}'/>
        <Setter Property='Background' Value='{DynamicResource ControlBgBrush}'/>
        <Setter Property='Padding' Value='10,7'/>
        <Setter Property='BorderThickness' Value='0'/>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='{x:Type ComboBoxItem}'>
                    <Border x:Name='ItemBorder' Background='{TemplateBinding Background}' Padding='{TemplateBinding Padding}' CornerRadius='6' Margin='2,1'>
                        <ContentPresenter />
                    </Border>
                    <ControlTemplate.Triggers>
                        <Trigger Property='IsHighlighted' Value='True'>
                            <Setter TargetName='ItemBorder' Property='Background' Value='{DynamicResource AccentSoftBrush}'/>
                            <Setter Property='Foreground' Value='{DynamicResource TextBrush}'/>
                        </Trigger>
                        <Trigger Property='IsSelected' Value='True'>
                            <Setter TargetName='ItemBorder' Property='Background' Value='{DynamicResource AccentBrush}'/>
                            <Setter Property='Foreground' Value='{DynamicResource AccentOnTextBrush}'/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>
    <ControlTemplate x:Key='LightComboBoxTemplate' TargetType='{x:Type ComboBox}'>
        <Grid>
            <ToggleButton x:Name='ToggleButton' Focusable='false' IsChecked='{Binding IsDropDownOpen, Mode=TwoWay, RelativeSource={RelativeSource TemplatedParent}}' ClickMode='Press'>
                <ToggleButton.Template>
                    <ControlTemplate TargetType='{x:Type ToggleButton}'>
                        <Border x:Name='BtnBorder' Background='{DynamicResource ControlBgBrush}' BorderBrush='{DynamicResource BorderBrush}' BorderThickness='1' CornerRadius='10' Padding='12,7'>
                            <Grid>
                                <Grid.ColumnDefinitions>
                                    <ColumnDefinition Width='*'/>
                                    <ColumnDefinition Width='20'/>
                                </Grid.ColumnDefinitions>
                                <Path x:Name='Arrow' Grid.Column='1' HorizontalAlignment='Center' VerticalAlignment='Center' Data='M 0 0 L 4 4 L 8 0 Z' Fill='{DynamicResource MutedTextBrush}'/>
                            </Grid>
                        </Border>
                        <ControlTemplate.Triggers>
                            <Trigger Property='IsMouseOver' Value='true'>
                                <Setter TargetName='BtnBorder' Property='BorderBrush' Value='{DynamicResource AccentBrush}'/>
                                <Setter TargetName='Arrow' Property='Fill' Value='{DynamicResource AccentBrush}'/>
                            </Trigger>
                            <Trigger Property='IsChecked' Value='true'>
                                <Setter TargetName='BtnBorder' Property='BorderBrush' Value='{DynamicResource AccentBrush}'/>
                                <Setter TargetName='Arrow' Property='Fill' Value='{DynamicResource AccentBrush}'/>
                            </Trigger>
                        </ControlTemplate.Triggers>
                    </ControlTemplate>
                </ToggleButton.Template>
            </ToggleButton>
            <ContentPresenter x:Name='ContentSite' IsHitTestVisible='False' Content='{TemplateBinding SelectionBoxItem}' ContentTemplate='{TemplateBinding SelectionBoxItemTemplate}' ContentTemplateSelector='{TemplateBinding ItemTemplateSelector}' Margin='12,0,28,0' VerticalAlignment='Center' HorizontalAlignment='Left'>
                <ContentPresenter.Resources>
                    <Style TargetType='{x:Type TextBlock}'>
                        <Setter Property='Foreground' Value='{DynamicResource TextBrush}'/>
                        <Setter Property='FontSize' Value='13.5'/>
                    </Style>
                </ContentPresenter.Resources>
            </ContentPresenter>
            <Popup x:Name='Popup' Placement='Bottom' IsOpen='{TemplateBinding IsDropDownOpen}' AllowsTransparency='True' Focusable='False' PopupAnimation='Slide'>
                <Grid x:Name='DropDown' SnapsToDevicePixels='True' MinWidth='{TemplateBinding ActualWidth}' MaxHeight='{TemplateBinding MaxDropDownHeight}'>
                    <Border x:Name='DropDownBorder' Background='{DynamicResource ControlBgBrush}' BorderBrush='{DynamicResource BorderBrush}' BorderThickness='1' CornerRadius='12' Margin='0,4,0,2' Padding='4'>
                        <Border.Effect>
                            <DropShadowEffect BlurRadius='10' ShadowDepth='3' Opacity='0.18' Color='#000000'/>
                        </Border.Effect>
                        <ScrollViewer SnapsToDevicePixels='True'>
                            <StackPanel IsItemsHost='True' KeyboardNavigation.DirectionalNavigation='Contained'/>
                        </ScrollViewer>
                    </Border>
                </Grid>
            </Popup>
        </Grid>
    </ControlTemplate>
    <Style TargetType='{x:Type ComboBox}'>
        <Setter Property='Foreground' Value='{DynamicResource TextBrush}'/>
        <Setter Property='Background' Value='{DynamicResource ControlBgBrush}'/>
        <Setter Property='BorderBrush' Value='{DynamicResource BorderBrush}'/>
        <Setter Property='BorderThickness' Value='1'/>
        <Setter Property='Height' Value='38'/>
        <Setter Property='FontFamily' Value='Segoe UI Variable Text, Segoe UI, sans-serif'/>
        <Setter Property='FontSize' Value='13.5'/>
        <Setter Property='Template' Value='{StaticResource LightComboBoxTemplate}'/>
    </Style>
    <Style TargetType='{x:Type ScrollBar}'>
        <Setter Property='Width' Value='8'/>
        <Setter Property='Background' Value='Transparent'/>
        <Setter Property='Template'>
            <Setter.Value>
                <ControlTemplate TargetType='{x:Type ScrollBar}'>
                    <Grid Background='Transparent'>
                        <Track x:Name='PART_Track' IsDirectionReversed='true'>
                            <Track.Thumb>
                                <Thumb>
                                    <Thumb.Template>
                                        <ControlTemplate TargetType='{x:Type Thumb}'>
                                            <Border CornerRadius='4' Background='{DynamicResource TrackBrush}' Margin='1,0,1,0'/>
                                        </ControlTemplate>
                                    </Thumb.Template>
                                </Thumb>
                            </Track.Thumb>
                        </Track>
                    </Grid>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>
</ResourceDictionary>";
                        _lightControlResources = (ResourceDictionary)System.Windows.Markup.XamlReader.Parse(lightXaml);
                    }
                    if (!win.Resources.MergedDictionaries.Contains(_lightControlResources))
                    {
                        win.Resources.MergedDictionaries.Add(_lightControlResources);
                    }
                }
            }
            catch { }
        }
    }

    public class RedirectRule
    {
        public string source { get; set; }
        public string target { get; set; }

        public RedirectRule() { }
        public RedirectRule(string s, string t) { source = s; target = t; }
    }

    public class UpdateCheckResult
    {
        public bool Success { get; set; }
        public string CurrentVersion { get; set; }
        public string PublishedAt { get; set; }
        public string ErrorMessage { get; set; }
    }

    public class BackupItem
    {
        public string id { get; set; }
        public string name { get; set; }
        public string type { get; set; } // "Game" or "App"
        public bool enabled { get; set; }
        public string description { get; set; }
        public List<string> paths { get; set; }
        public List<string> registryKeys { get; set; }
        public string lastBackup { get; set; }
        public long lastSize { get; set; }
        public List<string> cloudStores { get; set; }

        public BackupItem()
        {
            paths = new List<string>();
            registryKeys = new List<string>();
            cloudStores = new List<string>();
            enabled = true;
        }
    }

    public class DetectedGame
    {
        public string id { get; set; }
        public string name { get; set; }
        public long totalBytes { get; set; }
        public int fileCount { get; set; }
        public List<string> paths { get; set; }
        public List<string> registryKeys { get; set; }
        public List<string> cloudStores { get; set; }
        public bool alreadyAdded { get; set; }
        public bool isSelected { get; set; }

        public DetectedGame()
        {
            paths = new List<string>();
            registryKeys = new List<string>();
            cloudStores = new List<string>();
            isSelected = true;
        }
    }

    public class RootFolder
    {
        public string path { get; set; }
        public string store { get; set; } // "microsoft", "steam", "other", "epic", "gog"
    }

    public class AppConfig
    {
        public string language { get; set; } // "ru" or "en"
        public string theme { get; set; } // "dark" or "light"
        public string backupFolder { get; set; }
        public bool createZipArchive { get; set; }
        public int maxZipArchivesToKeep { get; set; }
        public int differentialLimit { get; set; }
        public string backupFormat { get; set; } // "simple", "zip", "both"
        public bool autoOnStartup { get; set; }
        public bool autoOnShutdown { get; set; }
        public bool autoCheckUpdates { get; set; }
        public bool onlyConstructive { get; set; }
        public bool lightModsMode { get; set; }
        public bool enableBackgroundAnimation { get; set; }

        // Appearance & Wallpaper
        public string themeMode { get; set; } // "dark", "light", "system"
        public string themePreset { get; set; }
        public string accentColor { get; set; }
        public string backgroundColor { get; set; }
        public string textColor { get; set; }
        public string customAccentColor { get; set; }
        public string customBackgroundColor { get; set; }
        public string customTextColor { get; set; }
        public string constellationColor { get; set; }
        public int contrast { get; set; }
        public bool glassTheme { get; set; }
        public string glassStyle { get; set; } // "off", "transparent", "frosted", "blurred", "liquid", "liquid3d"
        public string wallpaperPath { get; set; }
        public string wallpaperShowOn { get; set; } // "all", "main"
        public string wallpaperEffect { get; set; } // "none", "dithering", "ascii", "halftone", "scanlines"
        public string wallpaperScaling { get; set; } // "fill", "fit", "fit_width", "fit_height", "stretch", "original"
        public int wallpaperOpacity { get; set; }
        public int wallpaperSettingsOpacity { get; set; }
        public int wallpaperBlur { get; set; }
        public bool wallpaperSmoothFade { get; set; }

        // Scanning options for game saves
        public bool overrideMaxThreads { get; set; }
        public bool excludeStoreScreenshots { get; set; }
        public bool showDeselectedGames { get; set; }
        public bool showUnchangedGames { get; set; }
        public bool showUnscannedGames { get; set; }
        public bool cloudExcludeEpic { get; set; }
        public bool cloudExcludeGOG { get; set; }
        public bool cloudExcludeOrigin { get; set; }
        public bool cloudExcludeSteam { get; set; }
        public bool cloudExcludeUplay { get; set; }

        // Manifest
        public string manifestUrl { get; set; }
        public string manifestLastChecked { get; set; }
        public string manifestLastUpdated { get; set; }

        // Roots
        public List<RootFolder> roots { get; set; }

        // Exclusions
        public List<string> exclusionPaths { get; set; }
        public List<string> exclusionRegistry { get; set; }

        // Redirects
        public List<RedirectRule> redirects { get; set; }
        public bool reverseRedirectsOnRestore { get; set; }

        // Cloud Storage (Rclone)
        public string rclonePath { get; set; }
        public string rcloneRemote { get; set; }
        public string rcloneArgs { get; set; }
        public bool syncCloudOnBackup { get; set; }

        public string lastBackupTime { get; set; }
        public List<BackupItem> items { get; set; }

        public AppConfig()
        {
            language = "ru";
            theme = "dark";
            themeMode = "dark";
            themePreset = "ClearCore Midnight";
            accentColor = "#818CF8";
            backgroundColor = "#0F1117";
            textColor = "#F1F5F9";
            customAccentColor = "#818CF8";
            customBackgroundColor = "#0F1117";
            customTextColor = "#F1F5F9";
            constellationColor = "#A78BFA";
            contrast = 50;
            glassTheme = false;
            glassStyle = "off";
            wallpaperPath = "";
            wallpaperShowOn = "all";
            wallpaperEffect = "none";
            wallpaperScaling = "fill";
            wallpaperOpacity = 70;
            wallpaperSettingsOpacity = 30;
            wallpaperBlur = 0;
            wallpaperSmoothFade = true;

            backupFolder = "Storage";

            createZipArchive = true;
            maxZipArchivesToKeep = 7;
            differentialLimit = 0;
            backupFormat = "both";
            autoOnStartup = false;
            autoOnShutdown = false;
            autoCheckUpdates = true;
            onlyConstructive = true;
            lightModsMode = false;
            enableBackgroundAnimation = true;

            showDeselectedGames = true;
            showUnchangedGames = true;
            showUnscannedGames = true;

            manifestUrl = BackupEngine.DEFAULT_MANIFEST_URL;
            manifestLastChecked = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            manifestLastUpdated = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");

            roots = BackupEngine.DetectDefaultRoots();

            exclusionPaths = new List<string>();
            exclusionRegistry = new List<string>();
            redirects = new List<RedirectRule>();
            reverseRedirectsOnRestore = false;

            rclonePath = "";
            rcloneRemote = "";
            rcloneArgs = "--fast-list --ignore-checksum";
            syncCloudOnBackup = false;

            items = BackupEngine.GetDefaultBackupItems();
        }
    }

    public static class BackupEngine
    {
        public static string AppDir = DetermineAppDir();
        public static string ConfigPath = Path.Combine(AppDir, "config.json");
        public static string LogPath = Path.Combine(AppDir, "backup.log");

        private static bool IsSystemDirectory(string dir)
        {
            if (string.IsNullOrEmpty(dir)) return true;
            try
            {
                string winDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
                string sysDir = Environment.GetFolderPath(Environment.SpecialFolder.System);
                string norm = Path.GetFullPath(dir).TrimEnd('\\', '/');

                if (!string.IsNullOrEmpty(winDir) && norm.StartsWith(winDir.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase))
                    return true;
                if (!string.IsNullOrEmpty(sysDir) && norm.StartsWith(sysDir.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            catch { }
            return false;
        }

        private static string DetermineAppDir()
        {
            try
            {
                // 1. Check executing assembly location
                string asmLoc = System.Reflection.Assembly.GetExecutingAssembly().Location;
                if (!string.IsNullOrEmpty(asmLoc))
                {
                    string dir = Path.GetDirectoryName(asmLoc);
                    if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir) && !IsSystemDirectory(dir))
                    {
                        return Path.GetFullPath(dir);
                    }
                }
            }
            catch { }

            try
            {
                // 2. Check main process module
                var proc = System.Diagnostics.Process.GetCurrentProcess();
                if (proc != null && proc.MainModule != null)
                {
                    string procFile = proc.MainModule.FileName;
                    if (!string.IsNullOrEmpty(procFile))
                    {
                        string dir = Path.GetDirectoryName(procFile);
                        if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir) && !IsSystemDirectory(dir))
                            return Path.GetFullPath(dir);
                    }
                }
            }
            catch { }

            try
            {
                // 3. Check AppDomain BaseDirectory (only if not a system directory)
                string baseDir = AppDomain.CurrentDomain.BaseDirectory;
                if (!string.IsNullOrEmpty(baseDir) && Directory.Exists(baseDir) && !IsSystemDirectory(baseDir))
                {
                    return Path.GetFullPath(baseDir);
                }
            }
            catch { }

            // 4. Fallback to AppDomain BaseDirectory
            return AppDomain.CurrentDomain.BaseDirectory;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern int SHGetKnownFolderPath([MarshalAs(UnmanagedType.LPStruct)] Guid rfid, uint dwFlags, IntPtr hToken, out IntPtr pszPath);

        private static readonly Guid FOLDERID_Documents = new Guid("FDD39AD0-238F-46F9-ADB4-6C85480369C7");
        private static readonly Guid FOLDERID_SavedGames = new Guid("4C5C32FF-BB9D-43B0-B5B4-2D72E54EAAA4");
        private static readonly Guid FOLDERID_LocalAppDataLow = new Guid("A520A1A4-1780-4FF6-BD18-167343C5AF16");
        private static readonly Guid FOLDERID_Public = new Guid("DFDF76A2-C82A-4D63-906A-5644AC457385");

        private sealed class TimeoutWebClient : WebClient
        {
            private readonly int _timeoutMs;
            public TimeoutWebClient(int timeoutMs)
            {
                _timeoutMs = timeoutMs > 0 ? timeoutMs : 15000;
            }
            protected override WebRequest GetWebRequest(Uri address)
            {
                WebRequest req = base.GetWebRequest(address);
                if (req != null)
                {
                    req.Timeout = _timeoutMs;
                    var http = req as HttpWebRequest;
                    if (http != null)
                    {
                        http.ReadWriteTimeout = _timeoutMs;
                        http.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
                    }
                }
                return req;
            }
        }

        private static string GetKnownFolderPath(Guid folderId, string fallback)
        {
            IntPtr ptr = IntPtr.Zero;
            try
            {
                int hr = SHGetKnownFolderPath(folderId, 0, IntPtr.Zero, out ptr);
                if (hr == 0 && ptr != IntPtr.Zero)
                {
                    string path = Marshal.PtrToStringUni(ptr);
                    if (!string.IsNullOrWhiteSpace(path))
                        return path.TrimEnd('\\', '/');
                }
            }
            catch (Exception ex)
            {
                Log("Предупреждение SHGetKnownFolderPath (" + folderId + "): " + ex.Message);
            }
            finally
            {
                if (ptr != IntPtr.Zero)
                {
                    try { Marshal.FreeCoTaskMem(ptr); }
                    catch (Exception fex) { Log("Ошибка FreeCoTaskMem: " + fex.Message); }
                }
            }
            return (fallback ?? "").TrimEnd('\\', '/');
        }

        public static string GetKnownDocumentsPath()
        {
            string fallback = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            return GetKnownFolderPath(FOLDERID_Documents, fallback);
        }

        public static string GetKnownSavedGamesPath()
        {
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string fallback = string.IsNullOrEmpty(home) ? "" : Path.Combine(home, "Saved Games");
            return GetKnownFolderPath(FOLDERID_SavedGames, fallback);
        }

        public static string GetKnownLocalAppDataLowPath()
        {
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string fallback = string.IsNullOrEmpty(home) ? "" : Path.Combine(home, "AppData", "LocalLow");
            return GetKnownFolderPath(FOLDERID_LocalAppDataLow, fallback);
        }

        public static string GetKnownPublicPath()
        {
            string fallback = Environment.GetEnvironmentVariable("PUBLIC") ?? @"C:\Users\Public";
            return GetKnownFolderPath(FOLDERID_Public, fallback);
        }

        public static string GetSteamInstallPath()
        {
            string steamPath = null;
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam"))
                {
                    if (key != null) steamPath = key.GetValue("SteamPath") as string;
                }
                if (string.IsNullOrEmpty(steamPath))
                {
                    using (var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\Valve\Steam"))
                    {
                        if (key != null) steamPath = key.GetValue("InstallPath") as string;
                    }
                }
                if (string.IsNullOrEmpty(steamPath))
                {
                    using (var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Valve\Steam"))
                    {
                        if (key != null) steamPath = key.GetValue("InstallPath") as string;
                    }
                }
            }
            catch (Exception ex)
            {
                Log("Ошибка чтения пути Steam из реестра: " + ex.Message);
            }

            if (!string.IsNullOrEmpty(steamPath))
            {
                steamPath = steamPath.Replace('/', '\\').TrimEnd('\\');
                if (Directory.Exists(steamPath)) return steamPath;
            }

            string p86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            if (!string.IsNullOrEmpty(p86))
            {
                string cand = Path.Combine(p86, "Steam");
                if (Directory.Exists(cand)) return cand;
            }
            string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            if (!string.IsNullOrEmpty(pf))
            {
                string cand = Path.Combine(pf, "Steam");
                if (Directory.Exists(cand)) return cand;
            }
            return null;
        }

        public static string GetActiveSteamUserId(string steamPath)
        {
            if (string.IsNullOrEmpty(steamPath)) steamPath = GetSteamInstallPath();
            if (string.IsNullOrEmpty(steamPath)) return null;
            try
            {
                string userdataDir = Path.Combine(steamPath, "userdata");
                if (!Directory.Exists(userdataDir)) return null;
                string bestId = null;
                DateTime bestTime = DateTime.MinValue;
                foreach (var dir in Directory.GetDirectories(userdataDir))
                {
                    string name = Path.GetFileName(dir);
                    if (string.IsNullOrEmpty(name) || name == "0" || name.Equals("anonymous", StringComparison.OrdinalIgnoreCase))
                        continue;
                    bool allDigits = true;
                    for (int i = 0; i < name.Length; i++)
                    {
                        if (!char.IsDigit(name[i])) { allDigits = false; break; }
                    }
                    if (!allDigits) continue;
                    DateTime wt = Directory.GetLastWriteTimeUtc(dir);
                    if (bestId == null || wt > bestTime)
                    {
                        bestId = name;
                        bestTime = wt;
                    }
                }
                return bestId;
            }
            catch (Exception ex)
            {
                Log("Ошибка определения активного SteamID3: " + ex.Message);
                return null;
            }
        }

        public static bool IsDirectoryWritable(string dirPath, out string error)
        {
            error = "";
            if (string.IsNullOrWhiteSpace(dirPath))
            {
                error = I18n.CurrentLanguage == "en" ? "Path is empty." : "Путь не указан.";
                return false;
            }

            string probeFile = null;
            try
            {
                string full = Path.GetFullPath(dirPath);
                if (!Directory.Exists(full))
                    Directory.CreateDirectory(full);

                probeFile = Path.Combine(full, ".clearcore_write_test_" + Guid.NewGuid().ToString("N"));
                File.WriteAllText(probeFile, "ok", Encoding.ASCII);
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
            finally
            {
                if (!string.IsNullOrEmpty(probeFile))
                {
                    try { if (File.Exists(probeFile)) File.Delete(probeFile); }
                    catch (Exception dex) { Log("Не удалось удалить тестовый файл записи: " + dex.Message); }
                }
            }
        }

        public static bool TryGetFreeDiskSpace(string dirPath, out long freeBytes)
        {
            freeBytes = -1;
            try
            {
                if (string.IsNullOrWhiteSpace(dirPath)) return false;
                string root = Path.GetPathRoot(Path.GetFullPath(dirPath));
                if (string.IsNullOrEmpty(root)) return false;
                var di = new DriveInfo(root);
                if (!di.IsReady) return false;
                freeBytes = di.AvailableFreeSpace;
                return true;
            }
            catch (Exception ex)
            {
                Log("Ошибка проверки свободного места на диске: " + ex.Message);
                return false;
            }
        }

        private static bool HasPathPrefix(string fullPath, string prefix)
        {
            if (string.IsNullOrEmpty(fullPath) || string.IsNullOrEmpty(prefix)) return false;
            string pNorm = fullPath.Replace('/', '\\').TrimEnd('\\');
            string preNorm = prefix.Replace('/', '\\').TrimEnd('\\');
            if (string.IsNullOrEmpty(preNorm)) return false;
            return pNorm.Equals(preNorm, StringComparison.OrdinalIgnoreCase) ||
                   pNorm.StartsWith(preNorm + "\\", StringComparison.OrdinalIgnoreCase);
        }

        public static string ExpandPortablePath(string rawPath)
        {
            if (string.IsNullOrWhiteSpace(rawPath)) return rawPath;
            string p = rawPath.Trim();

            p = ReplaceCaseInsensitive(p, "%SAVEDGAMES%", GetKnownSavedGamesPath());
            p = ReplaceCaseInsensitive(p, "%DOCUMENTS%", GetKnownDocumentsPath());
            p = ReplaceCaseInsensitive(p, "%LOCALAPPDATALOW%", GetKnownLocalAppDataLowPath());
            p = ReplaceCaseInsensitive(p, "%LOCALAPPDATA%Low", GetKnownLocalAppDataLowPath());
            p = ReplaceCaseInsensitive(p, "%PUBLIC%", GetKnownPublicPath());

            string progData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
            if (!string.IsNullOrEmpty(progData))
                p = ReplaceCaseInsensitive(p, "%PROGRAMDATA%", progData);

            if (p.IndexOf("%STEAM_USERDATA%", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                string stPath = GetSteamInstallPath();
                if (!string.IsNullOrEmpty(stPath))
                    p = ReplaceCaseInsensitive(p, "%STEAM_USERDATA%", Path.Combine(stPath, "userdata"));
            }

            if (p.IndexOf("<steam-id>", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                string activeUid = GetActiveSteamUserId(null);
                if (!string.IsNullOrEmpty(activeUid))
                    p = ReplaceCaseInsensitive(p, "<steam-id>", activeUid);
            }

            try
            {
                return Environment.ExpandEnvironmentVariables(p);
            }
            catch (Exception ex)
            {
                Log("Ошибка разворачивания переменных среды (" + rawPath + "): " + ex.Message);
                return p;
            }
        }

        public static string GetStorageRoot(AppConfig cfg)
        {
            if (string.IsNullOrEmpty(AppDir) || !File.Exists(Path.Combine(AppDir, "config.json")))
            {
                AppDir = DetermineAppDir();
                ConfigPath = Path.Combine(AppDir, "config.json");
                LogPath = Path.Combine(AppDir, "backup.log");
            }
            string p = cfg != null ? cfg.backupFolder : null;
            if (string.IsNullOrWhiteSpace(p)) return Path.Combine(AppDir, "Storage");
            string exp = ExpandPortablePath(p.Trim());
            if (!Path.IsPathRooted(exp)) return Path.GetFullPath(Path.Combine(AppDir, exp));
            return exp;
        }

        static BackupEngine()
        {
            try
            {
                AppDir = DetermineAppDir();
                ConfigPath = Path.Combine(AppDir, "config.json");
                LogPath = Path.Combine(AppDir, "backup.log");
            }
            catch { }
        }

        public static void Log(string msg)
        {
            try
            {
                string line = string.Format("[{0:yyyy-MM-dd HH:mm:ss}] {1}", DateTime.Now, msg);
                File.AppendAllText(LogPath, line + Environment.NewLine, Encoding.UTF8);
            }
            catch { }
        }

        public static AppConfig LoadConfig()
        {
            if (File.Exists(ConfigPath))
            {
                try
                {
                    string json = File.ReadAllText(ConfigPath, Encoding.UTF8);
                    var js = new JavaScriptSerializer();
                    js.MaxJsonLength = int.MaxValue;
                    var cfg = js.Deserialize<AppConfig>(json);
                    if (cfg != null && cfg.items != null)
                    {
                        foreach (var it in cfg.items)
                        {
                            if (it.paths == null) it.paths = new List<string>();
                            if (it.registryKeys == null) it.registryKeys = new List<string>();
                            if (it.cloudStores == null) it.cloudStores = new List<string>();
                        }

                        // Smart portable storage folder: relative "Storage" or empty always points to local Storage folder
                        if (string.IsNullOrWhiteSpace(cfg.backupFolder) || 
                            cfg.backupFolder.Equals("Storage", StringComparison.OrdinalIgnoreCase) ||
                            cfg.backupFolder.Equals(Path.Combine(AppDir, "Storage"), StringComparison.OrdinalIgnoreCase))
                        {
                            cfg.backupFolder = "Storage";
                        }

                        if (string.IsNullOrEmpty(cfg.language)) cfg.language = "ru";
                        if (string.IsNullOrEmpty(cfg.theme)) cfg.theme = "dark";
                        if (string.IsNullOrEmpty(cfg.themeMode)) cfg.themeMode = cfg.theme == "light" ? "light" : "dark";
                        if (string.IsNullOrEmpty(cfg.themePreset) || cfg.themePreset == "Savero Midnight") cfg.themePreset = cfg.themeMode == "light" ? "Clean Daylight" : "ClearCore Midnight";
                        if (string.IsNullOrEmpty(cfg.accentColor)) cfg.accentColor = cfg.themeMode == "light" ? "#4F46E5" : "#818CF8";
                        if (string.IsNullOrEmpty(cfg.backgroundColor)) cfg.backgroundColor = cfg.themeMode == "light" ? "#F1F5F9" : "#0F1117";
                        if (string.IsNullOrEmpty(cfg.textColor)) cfg.textColor = cfg.themeMode == "light" ? "#0F172A" : "#F1F5F9";
                        if (string.IsNullOrEmpty(cfg.customAccentColor)) cfg.customAccentColor = cfg.accentColor;
                        if (string.IsNullOrEmpty(cfg.customBackgroundColor)) cfg.customBackgroundColor = cfg.backgroundColor;
                        if (string.IsNullOrEmpty(cfg.customTextColor)) cfg.customTextColor = cfg.textColor;
            if (string.IsNullOrEmpty(cfg.constellationColor)) cfg.constellationColor = "#A78BFA";
                        if (!json.Contains("\"contrast\"")) cfg.contrast = 50;
                        cfg.contrast = Math.Max(0, Math.Min(100, cfg.contrast));
                        if (string.IsNullOrEmpty(cfg.glassStyle))
                            cfg.glassStyle = cfg.glassTheme ? "frosted" : "off";
                        else
                            cfg.glassStyle = cfg.glassStyle.Trim().ToLowerInvariant();
                        if (cfg.glassStyle != "off" && cfg.glassStyle != "transparent" && cfg.glassStyle != "frosted" &&
                            cfg.glassStyle != "blurred" && cfg.glassStyle != "liquid" && cfg.glassStyle != "liquid3d")
                            cfg.glassStyle = cfg.glassTheme ? "frosted" : "off";
                        cfg.glassTheme = !string.Equals(cfg.glassStyle, "off", StringComparison.OrdinalIgnoreCase);
                        if (cfg.wallpaperPath == null) cfg.wallpaperPath = "";
                        if (string.IsNullOrEmpty(cfg.wallpaperShowOn)) cfg.wallpaperShowOn = "all";
                        if (string.IsNullOrEmpty(cfg.wallpaperEffect)) cfg.wallpaperEffect = "none";
                        if (string.IsNullOrEmpty(cfg.wallpaperScaling)) cfg.wallpaperScaling = "fill";
                        if (cfg.wallpaperScaling != "fill" && cfg.wallpaperScaling != "fit" && cfg.wallpaperScaling != "fit_width" &&
                            cfg.wallpaperScaling != "fit_height" && cfg.wallpaperScaling != "stretch" && cfg.wallpaperScaling != "original")
                            cfg.wallpaperScaling = "fill";
                        if (!json.Contains("\"wallpaperOpacity\"")) cfg.wallpaperOpacity = 70;
                        cfg.wallpaperOpacity = Math.Max(0, Math.Min(100, cfg.wallpaperOpacity));
                        if (!json.Contains("\"wallpaperSettingsOpacity\"")) cfg.wallpaperSettingsOpacity = 30;
                        cfg.wallpaperSettingsOpacity = Math.Max(0, Math.Min(100, cfg.wallpaperSettingsOpacity));
                        cfg.wallpaperBlur = Math.Max(0, Math.Min(30, cfg.wallpaperBlur));
                        if (!json.Contains("\"wallpaperSmoothFade\"")) cfg.wallpaperSmoothFade = true;
                        if (json.Contains("\"backupFormat\"") && !string.IsNullOrEmpty(cfg.backupFormat))
                        {
                            string bf = cfg.backupFormat.Trim().ToLowerInvariant();
                            if (bf != "simple" && bf != "zip" && bf != "both") bf = "both";
                            cfg.backupFormat = bf;
                            cfg.createZipArchive = (bf != "simple");
                        }
                        else
                        {
                            cfg.backupFormat = cfg.createZipArchive ? "both" : "simple";
                        }
                        cfg.maxZipArchivesToKeep = Math.Max(1, Math.Min(30, cfg.maxZipArchivesToKeep));
                        cfg.differentialLimit = Math.Max(0, Math.Min(10, cfg.differentialLimit));
                        if (string.IsNullOrEmpty(cfg.manifestUrl) || cfg.manifestUrl.IndexOf("reonsyy/Savero", StringComparison.OrdinalIgnoreCase) >= 0)
                            cfg.manifestUrl = DEFAULT_MANIFEST_URL;
                        if (cfg.roots == null || (!json.Contains("\"roots\"") && cfg.roots.Count == 0))
                        {
                            cfg.roots = DetectDefaultRoots();
                        }
                        if (string.IsNullOrWhiteSpace(cfg.manifestUrl) || cfg.manifestUrl.IndexOf("mtkennerly/", StringComparison.OrdinalIgnoreCase) >= 0)
                            cfg.manifestUrl = DEFAULT_MANIFEST_URL;
                        if (string.IsNullOrEmpty(cfg.manifestLastChecked))
                            cfg.manifestLastChecked = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                        if (string.IsNullOrEmpty(cfg.manifestLastUpdated))
                            cfg.manifestLastUpdated = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");

                        if (cfg.exclusionPaths == null) cfg.exclusionPaths = new List<string>();
                        if (cfg.exclusionRegistry == null) cfg.exclusionRegistry = new List<string>();
                        if (cfg.redirects == null) cfg.redirects = new List<RedirectRule>();
                        if (string.IsNullOrEmpty(cfg.rclonePath)) cfg.rclonePath = "";
                        if (string.IsNullOrEmpty(cfg.rcloneRemote)) cfg.rcloneRemote = "";
                        if (string.IsNullOrEmpty(cfg.rcloneArgs)) cfg.rcloneArgs = "--fast-list --ignore-checksum";

                        // If user has existing exclusions/redirects, import them if our lists are empty
                        if (cfg.exclusionPaths.Count == 0 && cfg.redirects.Count == 0)
                        {
                            ImportScannerConfig(cfg);
                        }

                        I18n.CurrentLanguage = cfg.language;
                        EnsureStorageStructure(cfg);
                        return cfg;
                    }
                }
                catch (Exception ex)
                {
                    Log("Ошибка чтения config.json: " + ex.Message);
                }
            }

            var defaultCfg = CreateDefaultConfig();
            ImportScannerConfig(defaultCfg);
            EnsureStorageStructure(defaultCfg);
            SaveConfig(defaultCfg);
            return defaultCfg;
        }

        public static void EnsureStorageStructure(AppConfig cfg)
        {
            try
            {
                string storageRoot = GetStorageRoot(cfg);
                if (string.IsNullOrWhiteSpace(storageRoot)) return;
                string root = Path.GetPathRoot(storageRoot);
                if (!string.IsNullOrEmpty(root) && storageRoot.TrimEnd('\\', '/').Equals(root.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase))
                    return;

                if (IsSystemDirectory(storageRoot)) return;

                if (!Directory.Exists(storageRoot)) Directory.CreateDirectory(storageRoot);
                string games = Path.Combine(storageRoot, "Games");
                if (!Directory.Exists(games)) Directory.CreateDirectory(games);
                string apps = Path.Combine(storageRoot, "Apps");
                if (!Directory.Exists(apps)) Directory.CreateDirectory(apps);
                string archives = Path.Combine(storageRoot, "Archives");
                if (!Directory.Exists(archives)) Directory.CreateDirectory(archives);
            }
            catch (Exception ex)
            {
                Log("Ошибка создания структуры Storage: " + ex.Message);
            }
        }

        public static void SaveConfig(AppConfig cfg)
        {
            try
            {
                var js = new JavaScriptSerializer();
                js.MaxJsonLength = int.MaxValue;
                string json = js.Serialize(cfg);
                File.WriteAllText(ConfigPath, json, Encoding.UTF8);
            }
            catch (Exception ex)
            {
                Log("Ошибка сохранения config.json: " + ex.Message);
            }
        }

        public static List<BackupItem> GetDefaultBackupItems()
        {
            return new List<BackupItem>();
        }

        public static AppConfig CreateDefaultConfig()
        {
            var cfg = new AppConfig();
            cfg.items = GetDefaultBackupItems();
            return cfg;
        }

        public static string NormalizeRegistryKey(string raw)
        {
            string k = raw.Trim().Replace('/', '\\');
            if (k.StartsWith("HKCU:\\", StringComparison.OrdinalIgnoreCase))
                k = "HKEY_CURRENT_USER\\" + k.Substring(6);
            else if (k.StartsWith("HKCU\\", StringComparison.OrdinalIgnoreCase))
                k = "HKEY_CURRENT_USER\\" + k.Substring(5);
            else if (k.StartsWith("HKLM:\\", StringComparison.OrdinalIgnoreCase))
                k = "HKEY_LOCAL_MACHINE\\" + k.Substring(6);
            else if (k.StartsWith("HKLM\\", StringComparison.OrdinalIgnoreCase))
                k = "HKEY_LOCAL_MACHINE\\" + k.Substring(5);
            else if (k.StartsWith(@"Компьютер\HKEY_CURRENT_USER\", StringComparison.OrdinalIgnoreCase))
                k = k.Substring(10);
            else if (k.StartsWith(@"Компьютер\HKEY_LOCAL_MACHINE\", StringComparison.OrdinalIgnoreCase))
                k = k.Substring(10);
            return k;
        }

        public static string SanitizeFileName(string name)
        {
            var invalid = Path.GetInvalidFileNameChars();
            var sb = new StringBuilder();
            foreach (char c in name)
            {
                if (invalid.Contains(c) || c == ':' || c == '*' || c == '?' || c == '/' || c == '\\' || c == '|' || c == '<' || c == '>')
                    sb.Append('_');
                else
                    sb.Append(c);
            }
            return sb.ToString().Trim();
        }

        private static void AddDetectedRoot(List<RootFolder> list, string store, string path)
        {
            if (list == null || string.IsNullOrWhiteSpace(path)) return;
            try
            {
                string clean = path.Replace('/', '\\').Trim().Trim('"').TrimEnd('\\');
                if (string.IsNullOrEmpty(clean) || !Directory.Exists(clean)) return;
                if (!list.Any(r => r.path.Equals(clean, StringComparison.OrdinalIgnoreCase)))
                {
                    list.Add(new RootFolder { store = store, path = clean });
                }
            }
            catch (Exception ex)
            {
                Log("Ошибка проверки корневой папки " + path + ": " + ex.Message);
            }
        }

        private static string ReadRegistryStringAnyView(string subKey, string valueName)
        {
            try
            {
                using (var k = Registry.LocalMachine.OpenSubKey(subKey))
                {
                    if (k != null)
                    {
                        string v = k.GetValue(valueName) as string;
                        if (!string.IsNullOrEmpty(v)) return v;
                    }
                }
            }
            catch (Exception ex)
            {
                Log("Предупреждение чтения реестра HKLM\\" + subKey + ": " + ex.Message);
            }
            return null;
        }

        public static List<RootFolder> DetectDefaultRoots()
        {
            var list = new List<RootFolder>();

            // 1. WindowsApps (Microsoft Store) & XboxGames across all fixed drives
            try
            {
                string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
                if (!string.IsNullOrEmpty(pf))
                    AddDetectedRoot(list, "microsoft", Path.Combine(pf, "WindowsApps"));

                foreach (var drive in DriveInfo.GetDrives())
                {
                    try
                    {
                        if (drive.IsReady && drive.DriveType == DriveType.Fixed)
                        {
                            AddDetectedRoot(list, "microsoft", Path.Combine(drive.Name, "XboxGames"));
                        }
                    }
                    catch (Exception dex)
                    {
                        Log("Предупреждение проверки диска для XboxGames: " + dex.Message);
                    }
                }
            }
            catch (Exception ex)
            {
                Log("Ошибка автоопределения Microsoft/Xbox папок: " + ex.Message);
            }

            // 2. Steam: auto-detect from Registry / ProgramFiles + scan libraryfolders.vdf
            try
            {
                string steamPath = GetSteamInstallPath();
                if (!string.IsNullOrEmpty(steamPath))
                {
                    AddDetectedRoot(list, "steam", steamPath);
                    try
                    {
                        string vdfPath = Path.Combine(steamPath, "steamapps", "libraryfolders.vdf");
                        if (File.Exists(vdfPath))
                        {
                            foreach (var line in File.ReadAllLines(vdfPath, Encoding.UTF8))
                            {
                                var m = System.Text.RegularExpressions.Regex.Match(line, @"""path""\s+""([^""]+)""");
                                if (!m.Success)
                                    m = System.Text.RegularExpressions.Regex.Match(line, @"^\s*""\d+""\s+""([A-Za-z]:\\[^""]+)""");
                                if (m.Success)
                                {
                                    string libPath = m.Groups[1].Value.Replace(@"\\", @"\").Trim();
                                    AddDetectedRoot(list, "steam", libPath);
                                }
                            }
                        }
                    }
                    catch (Exception vex)
                    {
                        Log("Ошибка чтения libraryfolders.vdf: " + vex.Message);
                    }
                }
            }
            catch (Exception ex)
            {
                Log("Ошибка автоопределения Steam: " + ex.Message);
            }

            // 3. Epic Games (LauncherInstalled.dat + Registry)
            try
            {
                string progData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
                if (!string.IsNullOrEmpty(progData))
                {
                    string installedDat = Path.Combine(progData, "Epic", "UnrealEngineLauncher", "LauncherInstalled.dat");
                    if (File.Exists(installedDat))
                    {
                        var js = new JavaScriptSerializer();
                        var data = js.Deserialize<Dictionary<string, object>>(File.ReadAllText(installedDat, Encoding.UTF8));
                        if (data != null && data.ContainsKey("InstallationList") && data["InstallationList"] is System.Collections.IEnumerable)
                        {
                            foreach (var obj in (System.Collections.IEnumerable)data["InstallationList"])
                            {
                                var entry = obj as IDictionary<string, object>;
                                if (entry == null || !entry.ContainsKey("InstallLocation") || entry["InstallLocation"] == null) continue;
                                string loc = entry["InstallLocation"].ToString().Replace('/', '\\').TrimEnd('\\');
                                if (!string.IsNullOrEmpty(loc) && Directory.Exists(loc))
                                {
                                    string parent = Path.GetDirectoryName(loc);
                                    AddDetectedRoot(list, "epic", string.IsNullOrEmpty(parent) ? loc : parent);
                                }
                            }
                        }
                    }
                }

                string epicReg = ReadRegistryStringAnyView(@"SOFTWARE\EpicGames\EpicGamesLauncher", "AppDataPath")
                                 ?? ReadRegistryStringAnyView(@"SOFTWARE\WOW6432Node\EpicGames\EpicGamesLauncher", "AppDataPath");
                if (!string.IsNullOrEmpty(epicReg))
                    AddDetectedRoot(list, "epic", epicReg);
            }
            catch (Exception ex)
            {
                Log("Ошибка автоопределения Epic Games: " + ex.Message);
            }

            // 4. GOG Galaxy
            try
            {
                string gogClient = ReadRegistryStringAnyView(@"SOFTWARE\WOW6432Node\GOG.com\GalaxyClient\paths", "client")
                                   ?? ReadRegistryStringAnyView(@"SOFTWARE\GOG.com\GalaxyClient\paths", "client");
                if (!string.IsNullOrEmpty(gogClient))
                    AddDetectedRoot(list, "gog", gogClient);

                using (var gamesKey = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\GOG.com\Games"))
                {
                    if (gamesKey != null)
                    {
                        foreach (var subName in gamesKey.GetSubKeyNames())
                        {
                            using (var gk = gamesKey.OpenSubKey(subName))
                            {
                                string gPath = gk != null ? gk.GetValue("path") as string : null;
                                if (!string.IsNullOrEmpty(gPath) && Directory.Exists(gPath))
                                {
                                    string parent = Path.GetDirectoryName(gPath.TrimEnd('\\'));
                                    AddDetectedRoot(list, "gog", string.IsNullOrEmpty(parent) ? gPath : parent);
                                }
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Log("Ошибка автоопределения GOG Galaxy: " + ex.Message);
            }

            // 5. EA App / Origin
            try
            {
                string eaLoc = ReadRegistryStringAnyView(@"SOFTWARE\Electronic Arts\EA Desktop", "InstallLocation")
                               ?? ReadRegistryStringAnyView(@"SOFTWARE\WOW6432Node\Electronic Arts\EA Desktop", "InstallLocation")
                               ?? ReadRegistryStringAnyView(@"SOFTWARE\WOW6432Node\Origin", "ClientPath");
                if (!string.IsNullOrEmpty(eaLoc))
                {
                    string dir = File.Exists(eaLoc) ? Path.GetDirectoryName(eaLoc) : eaLoc;
                    AddDetectedRoot(list, "origin", dir);
                }
            }
            catch (Exception ex)
            {
                Log("Ошибка автоопределения EA/Origin: " + ex.Message);
            }

            // 6. Ubisoft Connect / Uplay
            try
            {
                string ubiDir = ReadRegistryStringAnyView(@"SOFTWARE\WOW6432Node\Ubisoft\Launcher", "InstallDir")
                                ?? ReadRegistryStringAnyView(@"SOFTWARE\Ubisoft\Launcher", "InstallDir");
                if (!string.IsNullOrEmpty(ubiDir))
                    AddDetectedRoot(list, "uplay", ubiDir);

                using (var instKey = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\Ubisoft\Launcher\Installs"))
                {
                    if (instKey != null)
                    {
                        foreach (var subName in instKey.GetSubKeyNames())
                        {
                            using (var ik = instKey.OpenSubKey(subName))
                            {
                                string iPath = ik != null ? ik.GetValue("InstallDir") as string : null;
                                if (!string.IsNullOrEmpty(iPath) && Directory.Exists(iPath))
                                {
                                    string parent = Path.GetDirectoryName(iPath.Replace('/', '\\').TrimEnd('\\'));
                                    AddDetectedRoot(list, "uplay", string.IsNullOrEmpty(parent) ? iPath : parent);
                                }
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Log("Ошибка автоопределения Ubisoft/Uplay: " + ex.Message);
            }

            return list;
        }

        public const string DEFAULT_MANIFEST_URL = "https://raw.githubusercontent.com/reonsyy/ClearCore/main/data/manifest.yaml";
        public const string MANIFEST_URL = DEFAULT_MANIFEST_URL;

        public static string GetManifestFilePath()
        {
            string clearCoreDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ClearCore");
            if (!Directory.Exists(clearCoreDir)) Directory.CreateDirectory(clearCoreDir);
            string targetPath = Path.Combine(clearCoreDir, "manifest.yaml");

            if (!File.Exists(targetPath))
            {
                string[] fallbacks = new string[]
                {
                    Path.Combine(AppDir, "data", "manifest.yaml"),
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Backuper", "scanner", "manifest.yaml")
                };
                foreach (var fb in fallbacks)
                {
                    if (File.Exists(fb))
                    {
                        try
                        {
                            File.Copy(fb, targetPath, true);
                            break;
                        }
                        catch (Exception ex)
                        {
                            Log("Ошибка копирования локального манифеста (" + fb + "): " + ex.Message);
                        }
                    }
                }
            }
            return targetPath;
        }

        private static bool IsValidManifestFile(string path, out string reason)
        {
            reason = "";
            try
            {
                if (!File.Exists(path))
                {
                    reason = "file not found";
                    return false;
                }
                var fi = new FileInfo(path);
                if (fi.Length < 1024)
                {
                    reason = "file too small (" + fi.Length + " bytes)";
                    return false;
                }
                using (var sr = new StreamReader(path, Encoding.UTF8))
                {
                    char[] buf = new char[4096];
                    int read = sr.Read(buf, 0, buf.Length);
                    string head = new string(buf, 0, read);
                    string lower = head.ToLowerInvariant();
                    if (lower.Contains("<html") || lower.Contains("<!doctype"))
                    {
                        reason = "HTML error page received instead of YAML manifest";
                        return false;
                    }
                    if (!lower.Contains("files:") && !lower.Contains("registry:") &&
                        !lower.Contains("steam:") && !lower.Contains("installdir:"))
                    {
                        reason = "YAML manifest markers missing";
                        return false;
                    }
                }
                return true;
            }
            catch (Exception ex)
            {
                reason = ex.Message;
                return false;
            }
        }

        public static bool UpdateManifest(AppConfig cfg, Action<string> logCallback = null)
        {
            if (logCallback != null) logCallback(I18n.CurrentLanguage == "en" ? "Downloading latest PCGamingWiki game database..." : "Скачивание последней базы игр PCGamingWiki...");
            string targetPath = GetManifestFilePath();
            string tempPath = targetPath + ".tmp";
            try
            {
                try
                {
                    System.Net.ServicePointManager.SecurityProtocol |= (System.Net.SecurityProtocolType)3072 | (System.Net.SecurityProtocolType)12288;
                }
                catch (Exception spEx)
                {
                    Log("Предупреждение настройки TLS для манифеста: " + spEx.Message);
                }

                string downloadUrl = (cfg != null && !string.IsNullOrWhiteSpace(cfg.manifestUrl))
                    ? cfg.manifestUrl.Trim()
                    : DEFAULT_MANIFEST_URL;

                if (!downloadUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                    !downloadUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException("Invalid manifest URL scheme: " + downloadUrl);
                }

                if (File.Exists(tempPath)) File.Delete(tempPath);

                using (var wc = new TimeoutWebClient(30000))
                {
                    wc.Headers[System.Net.HttpRequestHeader.UserAgent] = "ClearCore/2.0";
                    wc.Encoding = Encoding.UTF8;
                    wc.DownloadFile(downloadUrl, tempPath);
                }

                string invalidReason;
                if (!IsValidManifestFile(tempPath, out invalidReason))
                {
                    throw new InvalidDataException("Manifest validation failed: " + invalidReason);
                }

                if (File.Exists(targetPath)) File.Delete(targetPath);
                File.Move(tempPath, targetPath);

                if (cfg != null)
                {
                    string nowStr = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                    cfg.manifestLastChecked = nowStr;
                    cfg.manifestLastUpdated = nowStr;
                    SaveConfig(cfg);
                }
                Log("База манифеста успешно обновлена: " + targetPath);
                return true;
            }
            catch (Exception ex)
            {
                Log("Ошибка обновления манифеста: " + ex.Message);
                if (cfg != null)
                {
                    cfg.manifestLastChecked = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                    SaveConfig(cfg);
                }
                return false;
            }
            finally
            {
                try
                {
                    if (File.Exists(tempPath)) File.Delete(tempPath);
                }
                catch (Exception dex)
                {
                    Log("Не удалось удалить временный файл манифеста: " + dex.Message);
                }
            }
        }

        public static void SyncScannerConfig(AppConfig cfg)
        {
            // Встроенный сканер ClearCore работает напрямую в памяти
        }

        public static void ImportScannerConfig(AppConfig cfg)
        {
            // Встроенный сканер ClearCore работает напрямую в памяти
        }

        private static bool RunProcessWithTimeout(string fileName, string arguments, int timeoutMs, out int exitCode, out string stdout, out string stderr)
        {
            exitCode = -1;
            stdout = "";
            stderr = "";
            try
            {
                var psi = new ProcessStartInfo(fileName, arguments)
                {
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    StandardOutputEncoding = Encoding.UTF8,
                    StandardErrorEncoding = Encoding.UTF8
                };
                var outSb = new StringBuilder();
                var errSb = new StringBuilder();
                using (var p = new Process())
                {
                    p.StartInfo = psi;
                    p.OutputDataReceived += (s, e) => { if (e.Data != null) outSb.AppendLine(e.Data); };
                    p.ErrorDataReceived += (s, e) => { if (e.Data != null) errSb.AppendLine(e.Data); };
                    if (!p.Start())
                    {
                        stderr = "Failed to start " + fileName;
                        return false;
                    }
                    p.BeginOutputReadLine();
                    p.BeginErrorReadLine();
                    if (!p.WaitForExit(timeoutMs))
                    {
                        try { p.Kill(); }
                        catch (Exception kex) { Log("Ошибка завершения зависшего процесса " + fileName + ": " + kex.Message); }
                        stderr = "Process timed out: " + fileName;
                        return false;
                    }
                    p.WaitForExit();
                    exitCode = p.ExitCode;
                }
                stdout = outSb.ToString();
                stderr = errSb.ToString();
                return true;
            }
            catch (Exception ex)
            {
                stderr = ex.Message;
                Log(string.Format("Ошибка запуска процесса {0}: {1}", fileName, ex.Message));
                return false;
            }
        }

        public static string FindRclonePath(AppConfig cfg)
        {
            if (cfg != null && !string.IsNullOrWhiteSpace(cfg.rclonePath))
            {
                string clean = ExpandPortablePath(cfg.rclonePath.Trim().Trim('"', '\''));
                if (File.Exists(clean))
                    return Path.GetFullPath(clean);

                if (Directory.Exists(clean))
                {
                    string candidate = Path.Combine(clean, "rclone.exe");
                    if (File.Exists(candidate)) return Path.GetFullPath(candidate);
                }
            }

            string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            var candidates = new List<string>
            {
                Path.Combine(AppDir, "rclone.exe"),
                Path.Combine(appData, "ClearCore", "rclone.exe")
            };
            if (!string.IsNullOrEmpty(pf)) candidates.Add(Path.Combine(pf, "rclone", "rclone.exe"));
            if (!string.IsNullOrEmpty(localApp)) candidates.Add(Path.Combine(localApp, "rclone", "rclone.exe"));

            foreach (var c in candidates)
            {
                if (!string.IsNullOrEmpty(c) && File.Exists(c)) return Path.GetFullPath(c);
            }

            int code;
            string outStr, errStr;
            if (RunProcessWithTimeout("where.exe", "rclone.exe", 5000, out code, out outStr, out errStr) && code == 0 && !string.IsNullOrWhiteSpace(outStr))
            {
                string firstLine = outStr.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)[0].Trim();
                if (File.Exists(firstLine)) return Path.GetFullPath(firstLine);
            }

            return null;
        }

        public static string GetRcloneVersion(string rcloneExe)
        {
            if (string.IsNullOrEmpty(rcloneExe) || !File.Exists(rcloneExe)) return null;
            int code;
            string outStr, errStr;
            if (RunProcessWithTimeout(rcloneExe, "version", 5000, out code, out outStr, out errStr) && !string.IsNullOrWhiteSpace(outStr))
            {
                string[] lines = outStr.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                if (lines.Length > 0) return lines[0].Trim();
            }
            return null;
        }

        public static List<string> GetRcloneRemotes(string rcloneExe)
        {
            var remotes = new List<string>();
            if (string.IsNullOrEmpty(rcloneExe) || !File.Exists(rcloneExe)) return remotes;
            int code;
            string outStr, errStr;
            if (RunProcessWithTimeout(rcloneExe, "listremotes", 5000, out code, out outStr, out errStr) && code == 0 && !string.IsNullOrEmpty(outStr))
            {
                var lines = outStr.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                foreach (var line in lines)
                {
                    string r = line.Trim();
                    if (!string.IsNullOrEmpty(r)) remotes.Add(r);
                }
            }
            return remotes;
        }

        private static string SanitizeRcloneArgs(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "--fast-list --ignore-checksum";
            var sb = new StringBuilder(raw.Length);
            foreach (char ch in raw.Trim())
            {
                if (ch == '\r' || ch == '\n' || ch == '\0' || ch == '&' || ch == '|' || ch == ';' || ch == '>' || ch == '<')
                    continue;
                sb.Append(ch);
            }
            string cleaned = sb.ToString().Trim();
            return string.IsNullOrEmpty(cleaned) ? "--fast-list --ignore-checksum" : cleaned;
        }

        public static bool SyncCloud(AppConfig cfg, Action<string> logCallback = null)
        {
            bool isEn = I18n.CurrentLanguage == "en";
            string rcloneExe = FindRclonePath(cfg);
            if (string.IsNullOrEmpty(rcloneExe))
            {
                if (logCallback != null) logCallback(isEn ? "Cloud: rclone.exe not found." : "Облако: rclone.exe не найден.");
                return false;
            }
            if (cfg == null || string.IsNullOrWhiteSpace(cfg.rcloneRemote) || cfg.rcloneRemote.Trim().StartsWith("(") ||
                cfg.rcloneRemote.Contains("\r") || cfg.rcloneRemote.Contains("\n"))
            {
                if (logCallback != null) logCallback(isEn ? "Cloud: remote storage is not selected." : "Облако: удаленное хранилище (remote) не выбрано.");
                return false;
            }

            string localFolder = GetStorageRoot(cfg);
            if (!Directory.Exists(localFolder))
            {
                if (logCallback != null) logCallback(isEn ? "Cloud: backup folder does not exist yet." : "Облако: папка бэкапов ещё не создана.");
                return false;
            }

            string remoteName = cfg.rcloneRemote.Trim().TrimEnd(':');
            string remoteDest = remoteName + ":ClearCore";
            string safeArgs = SanitizeRcloneArgs(cfg.rcloneArgs);
            string args = string.Format("sync \"{0}\" \"{1}\" {2}", localFolder, remoteDest, safeArgs);

            if (logCallback != null) logCallback(string.Format(isEn ? "Syncing with cloud {0}..." : "Синхронизация с облаком {0}...", remoteDest));
            Log("Запуск rclone sync: " + args);

            int code;
            string outStr, errStr;
            bool ran = RunProcessWithTimeout(rcloneExe, args, 1800000, out code, out outStr, out errStr);
            if (ran && code == 0)
            {
                Log("Синхронизация с облаком успешно завершена: " + outStr.Trim());
                if (logCallback != null) logCallback(isEn ? "Cloud sync completed successfully!" : "Облачная синхронизация завершена успешно!");
                return true;
            }
            else
            {
                string errMsg = !string.IsNullOrWhiteSpace(errStr) ? errStr.Trim() : outStr.Trim();
                Log("Ошибка синхронизации rclone (code=" + code + "): " + errMsg);
                if (logCallback != null) logCallback((isEn ? "rclone error: " : "Ошибка rclone: ") + errMsg);
                return false;
            }
        }

        public static Task<UpdateCheckResult> CheckUpdatesAsync()
        {
            return Task.Run(() =>
            {
                var info = UpdateManager.CheckForUpdates();
                return new UpdateCheckResult
                {
                    Success = info != null && info.CheckSucceeded,
                    CurrentVersion = info != null ? info.CurrentVersion : UpdateManager.CURRENT_VERSION,
                    PublishedAt = info != null ? info.LatestVersion : "",
                    ErrorMessage = info != null ? info.ErrorMessage : null
                };
            });
        }

        private static bool WildcardMatch(string text, string pattern)
        {
            try
            {
                string regex = "^" + System.Text.RegularExpressions.Regex.Escape(pattern)
                    .Replace("\\*", ".*")
                    .Replace("\\?", ".") + "$";
                return System.Text.RegularExpressions.Regex.IsMatch(text, regex, System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            }
            catch (Exception ex)
            {
                Log("Ошибка wildcard-фильтра (" + pattern + "): " + ex.Message);
                return false;
            }
        }

        public static bool IsPathExcluded(string fullPath, AppConfig cfg)
        {
            if (cfg == null || string.IsNullOrWhiteSpace(fullPath)) return false;

            string lower = fullPath.ToLowerInvariant();
            string name = Path.GetFileName(fullPath).ToLowerInvariant();

            // 1. Исключение файлов инсталляторов, установщиков и пакетов обновлений
            if (name == "installer.exe" || name.EndsWith("setup.exe") || name.EndsWith("updater.exe") || name == "update.exe" ||
                name.EndsWith(".msi") || name.EndsWith(".msix") || name.EndsWith(".appx") || name.EndsWith(".nupkg"))
            {
                return true;
            }

            // 2. Исключение папок обновлений и инсталляторов
            if (lower.Contains(@"\-updater\") || lower.Contains(@"/_updater/") || 
                lower.Contains(@"\updater\") || lower.Contains(@"/updater/") ||
                lower.EndsWith("-updater") || lower.EndsWith("_updater") ||
                lower.Contains(@"-updater\") || lower.Contains(@"-updater/") ||
                lower.Contains(@"\updates\") || lower.Contains(@"/updates/") ||
                lower.EndsWith(@"\updates") || lower.EndsWith("/updates"))
            {
                return true;
            }

            // 3. Исключение системных файлов библиотек и движков (Electron/Chromium/Vulkan/DirectX)
            if (name == "vk_swiftshader_icd.json" || name.StartsWith("vulkan_icd") || name == "dxil.json" ||
                name == "package.json" || name == "package-lock.json" || name == "tsconfig.json" ||
                name == "icudtl.dat" || name == "v8_context_snapshot.bin" || name == "snapshot_blob.bin")
            {
                return true;
            }

            // 4. Исключение тяжелых временных кэшей браузерных движков, WebView2, Electron, Chrome, CEF
            if (lower.Contains(@"\ebwebview\") || lower.Contains(@"/ebwebview/") || lower.EndsWith(@"\ebwebview") || lower.EndsWith(@"/ebwebview") ||
                lower.Contains(@"\code cache\") || lower.Contains(@"/code cache/") || lower.EndsWith(@"\code cache") || lower.EndsWith(@"/code cache") ||
                lower.Contains(@"\gpucache\") || lower.Contains(@"/gpucache/") || lower.EndsWith(@"\gpucache") || lower.EndsWith(@"/gpucache") ||
                lower.Contains(@"\dawncache\") || lower.Contains(@"/dawncache/") || lower.EndsWith(@"\dawncache") || lower.EndsWith(@"/dawncache") ||
                lower.Contains(@"\dawngraphitecache\") || lower.Contains(@"/dawngraphitecache/") || lower.EndsWith(@"\dawngraphitecache") || lower.EndsWith(@"/dawngraphitecache") ||
                lower.Contains(@"\dawnwebgpucache\") || lower.Contains(@"/dawnwebgpucache/") || lower.EndsWith(@"\dawnwebgpucache") || lower.EndsWith(@"/dawnwebgpucache") ||
                lower.Contains(@"\shadercache\") || lower.Contains(@"/shadercache/") || lower.EndsWith(@"\shadercache") || lower.EndsWith(@"/shadercache") ||
                lower.Contains(@"\grshadercache\") || lower.Contains(@"/grshadercache/") || lower.EndsWith(@"\grshadercache") || lower.EndsWith(@"/grshadercache") ||
                lower.Contains(@"\d3dscache\") || lower.Contains(@"/d3dscache/") || lower.EndsWith(@"\d3dscache") || lower.EndsWith(@"/d3dscache") ||
                lower.Contains(@"\directxshadercache\") || lower.Contains(@"/directxshadercache/") || lower.EndsWith(@"\directxshadercache") || lower.EndsWith(@"/directxshadercache") ||
                lower.Contains(@"\dxcompletecache\") || lower.Contains(@"/dxcompletecache/") || lower.EndsWith(@"\dxcompletecache") || lower.EndsWith(@"/dxcompletecache") ||
                lower.Contains(@"\glcache\") || lower.Contains(@"/glcache/") || lower.EndsWith(@"\glcache") || lower.EndsWith(@"/glcache") ||
                lower.Contains(@"\vkcache\") || lower.Contains(@"/vkcache/") || lower.EndsWith(@"\vkcache") || lower.EndsWith(@"/vkcache") ||
                lower.Contains(@"\blob_storage\") || lower.Contains(@"/blob_storage/") || lower.EndsWith(@"\blob_storage") || lower.EndsWith(@"/blob_storage") ||
                lower.Contains(@"\cachestorage\") || lower.Contains(@"/cachestorage/") || lower.EndsWith(@"\cachestorage") || lower.EndsWith(@"/cachestorage") ||
                lower.Contains(@"\cache_data\") || lower.Contains(@"/cache_data/") || lower.EndsWith(@"\cache_data") || lower.EndsWith(@"/cache_data") ||
                lower.Contains(@"\shared dictionary\") || lower.Contains(@"/shared dictionary/") || lower.EndsWith(@"\shared dictionary") || lower.EndsWith(@"/shared dictionary") ||
                lower.Contains(@"\session storage\") || lower.Contains(@"/session storage/") || lower.EndsWith(@"\session storage") || lower.EndsWith(@"/session storage") ||
                lower.Contains(@"\__pycache__\") || lower.Contains(@"/__pycache__/") || lower.EndsWith(@"\__pycache__") || lower.EndsWith(@"/__pycache__") ||
                lower.Contains(@"\node_modules\.cache\") || lower.Contains(@"/node_modules/.cache/") ||
                lower.Contains(@"\deriveddatacache\") || lower.Contains(@"/deriveddatacache/") ||
                lower.Contains(@"\intermediate\") || lower.Contains(@"/intermediate/"))
            {
                return true;
            }

            // 5. Исключение отчетов об ошибках, дампов памяти, логов и системного мусора
            if (name.EndsWith(".dmp") || name.EndsWith(".mdmp") || name.EndsWith(".hdmp") || name.EndsWith(".stackdump") ||
                name.EndsWith(".etl") || name.StartsWith("hs_err_pid") || name.EndsWith(".hprof") ||
                name == "thumbs.db" || name == "desktop.ini" || name == ".ds_store")
            {
                return true;
            }
            if (lower.Contains(@"\crashpad\") || lower.Contains(@"/crashpad/") || lower.EndsWith(@"\crashpad") || lower.EndsWith(@"/crashpad") ||
                lower.Contains(@"\crashreports\") || lower.Contains(@"/crashreports/") || lower.EndsWith(@"\crashreports") || lower.EndsWith(@"/crashreports") ||
                lower.Contains(@"\crashes\") || lower.Contains(@"/crashes/") || lower.EndsWith(@"\crashes") || lower.EndsWith(@"/crashes") ||
                lower.Contains(@"\minidumps\") || lower.Contains(@"/minidumps/") || lower.EndsWith(@"\minidumps") || lower.EndsWith(@"/minidumps") ||
                lower.Contains(@"\logs\") || lower.Contains(@"/logs/") || lower.EndsWith(@"\logs") || lower.EndsWith(@"/logs") ||
                lower.Contains(@"\saved\crashes\") || lower.Contains(@"/saved/crashes/") ||
                lower.Contains(@"\saved\logs\") || lower.Contains(@"/saved/logs/") ||
                lower.Contains(@"\saved\config\crashreportclient\") || lower.Contains(@"/saved/config/crashreportclient/"))
            {
                return true;
            }

            // 6. Исключение скриншотов из магазинов (excludeStoreScreenshots)
            if (cfg.excludeStoreScreenshots)
            {
                if (lower.Contains(@"\screenshots\") || lower.Contains("/screenshots/") ||
                    lower.EndsWith(@"\screenshots") || lower.EndsWith("/screenshots") ||
                    lower.Contains(@"\screenshot\") || lower.Contains("/screenshot/") ||
                    lower.EndsWith(@"\screenshot") || lower.EndsWith("/screenshot") ||
                    lower.Contains(@"\captures\") || lower.Contains("/captures/") ||
                    lower.EndsWith(@"\captures") || lower.EndsWith("/captures") ||
                    (lower.Contains(@"\760\remote\") && (lower.EndsWith(".jpg") || lower.EndsWith(".jpeg") ||
                     lower.EndsWith(".png") || lower.EndsWith(".bmp") || lower.EndsWith(".tga") || lower.EndsWith(".webp"))))
                {
                    return true;
                }
            }

            // 7. Пользовательские пути исключений (exclusionPaths)
            if (cfg.exclusionPaths != null && cfg.exclusionPaths.Count > 0)
            {
                string normPath = fullPath.Replace('/', '\\').TrimEnd('\\');
                string fileNameOnly = Path.GetFileName(normPath);
                foreach (var rawEx in cfg.exclusionPaths)
                {
                    if (string.IsNullOrWhiteSpace(rawEx)) continue;
                    string normEx = ExpandPortablePath(rawEx.Trim()).Replace('/', '\\').TrimEnd('\\');
                    if (string.IsNullOrEmpty(normEx)) continue;

                    if (normPath.Equals(normEx, StringComparison.OrdinalIgnoreCase) ||
                        normPath.StartsWith(normEx + "\\", StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }

                    if (normEx.IndexOf('*') >= 0 || normEx.IndexOf('?') >= 0)
                    {
                        string target = normEx.Contains("\\") ? normPath : fileNameOnly;
                        if (WildcardMatch(target, normEx))
                            return true;
                    }
                    else if (!normEx.Contains("\\"))
                    {
                        if (fileNameOnly.Equals(normEx, StringComparison.OrdinalIgnoreCase) ||
                            normPath.IndexOf("\\" + normEx + "\\", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            return true;
                        }
                    }
                }
            }
            return false;
        }

        public static bool IsRegistryExcluded(string regKey, AppConfig cfg)
        {
            if (cfg == null || cfg.exclusionRegistry == null || cfg.exclusionRegistry.Count == 0 || string.IsNullOrWhiteSpace(regKey))
                return false;

            string norm = NormalizeRegistryKey(regKey);
            foreach (var ex in cfg.exclusionRegistry)
            {
                if (string.IsNullOrWhiteSpace(ex)) continue;
                string normEx = NormalizeRegistryKey(ex);
                if (norm.Equals(normEx, StringComparison.OrdinalIgnoreCase) ||
                    norm.StartsWith(normEx + "\\", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        private sealed class ManifestGameEntry
        {
            public string Name;
            public List<string> RawFiles = new List<string>();
            public List<string> RawRegistry = new List<string>();
            public List<string> InstallDirs = new List<string>();
            public List<string> CloudStores = new List<string>();
        }

        private static List<string> GetAllSteamUserdataDirs(string steamPath, AppConfig cfg)
        {
            var dirs = new List<string>();
            Action<string> tryAdd = p =>
            {
                if (string.IsNullOrWhiteSpace(p)) return;
                try
                {
                    if (Directory.Exists(p) && !dirs.Contains(p, StringComparer.OrdinalIgnoreCase))
                        dirs.Add(p);
                }
                catch (Exception ex) { Log("Ошибка проверки userdata " + p + ": " + ex.Message); }
            };

            if (!string.IsNullOrEmpty(steamPath))
                tryAdd(Path.Combine(steamPath, "userdata"));

            if (cfg != null && cfg.roots != null)
            {
                foreach (var r in cfg.roots)
                {
                    if (r == null || string.IsNullOrWhiteSpace(r.path)) continue;
                    if (string.Equals(r.store, "steam", StringComparison.OrdinalIgnoreCase))
                    {
                        string exp = ExpandPortablePath(r.path.Trim());
                        tryAdd(Path.Combine(exp, "userdata"));
                    }
                }
            }
            return dirs;
        }

        public static List<DetectedGame> ScanGames(AppConfig currentConfig, Action<string> progressCallback = null)
        {
            var foundGames = new Dictionary<string, DetectedGame>(StringComparer.OrdinalIgnoreCase);

            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string docs = GetKnownDocumentsPath();
            string savedGames = GetKnownSavedGamesPath();
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string localAppLow = GetKnownLocalAppDataLowPath();
            string progData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
            string publicDir = GetKnownPublicPath();
            string userName = Environment.UserName;

            // 1. Поиск путей Steam, библиотек игр и пользовательских папок из настроек (roots)
            string steamPath = GetSteamInstallPath();
            var gameInstallBases = new List<string>();
            Action<string> addInstallBase = dir =>
            {
                if (string.IsNullOrWhiteSpace(dir)) return;
                try
                {
                    string clean = dir.Replace('/', '\\').TrimEnd('\\');
                    if (Directory.Exists(clean) && !gameInstallBases.Contains(clean, StringComparer.OrdinalIgnoreCase))
                        gameInstallBases.Add(clean);
                }
                catch (Exception ex) { Log("Ошибка проверки каталога игр " + dir + ": " + ex.Message); }
            };

            if (!string.IsNullOrEmpty(steamPath))
            {
                addInstallBase(Path.Combine(steamPath, "steamapps", "common"));
                string vdf = Path.Combine(steamPath, "steamapps", "libraryfolders.vdf");
                if (File.Exists(vdf))
                {
                    try
                    {
                        foreach (var line in File.ReadAllLines(vdf, Encoding.UTF8))
                        {
                            var m = System.Text.RegularExpressions.Regex.Match(line, @"""path""\s+""([^""]+)""");
                            if (!m.Success)
                                m = System.Text.RegularExpressions.Regex.Match(line, @"^\s*""\d+""\s+""([A-Za-z]:\\[^""]+)""");
                            if (m.Success)
                            {
                                string p = m.Groups[1].Value.Replace(@"\\", @"\").Trim();
                                addInstallBase(Path.Combine(p, "steamapps", "common"));
                            }
                        }
                    }
                    catch (Exception ex) { Log("Ошибка чтения libraryfolders.vdf: " + ex.Message); }
                }
            }

            if (currentConfig != null && currentConfig.roots != null)
            {
                foreach (var r in currentConfig.roots)
                {
                    if (r == null || string.IsNullOrWhiteSpace(r.path)) continue;
                    string rp = ExpandPortablePath(r.path.Trim()).Replace('/', '\\').TrimEnd('\\');
                    if (!Directory.Exists(rp)) continue;

                    if (string.Equals(r.store, "steam", StringComparison.OrdinalIgnoreCase))
                    {
                        addInstallBase(Path.Combine(rp, "steamapps", "common"));
                        addInstallBase(rp);
                    }
                    else
                    {
                        addInstallBase(rp);
                        addInstallBase(Path.Combine(rp, "Games"));
                    }
                }
            }

            var steamUserdataDirs = GetAllSteamUserdataDirs(steamPath, currentConfig);

            // 2. Проверяем наличие манифеста
            string manifestPath = GetManifestFilePath();
            if (!File.Exists(manifestPath))
            {
                if (progressCallback != null) progressCallback(I18n.CurrentLanguage == "en" ? "Downloading PCGamingWiki game database..." : "Загрузка базы игр PCGamingWiki...");
                UpdateManifest(currentConfig, progressCallback);
            }

            if (File.Exists(manifestPath))
            {
                if (progressCallback != null) progressCallback(I18n.CurrentLanguage == "en" ? "Scanning game database..." : "Сканирование базы игр...");
                try
                {
                    var entries = new List<ManifestGameEntry>();
                    ManifestGameEntry cur = null;
                    string currentSection = null;

                    using (var reader = new StreamReader(manifestPath, Encoding.UTF8))
                    {
                        string line;
                        while ((line = reader.ReadLine()) != null)
                        {
                            if (line.Length == 0 || line.StartsWith("#")) continue;

                            if (line[0] != ' ' && line.EndsWith(":"))
                            {
                                if (cur != null && !string.IsNullOrEmpty(cur.Name))
                                    entries.Add(cur);
                                cur = new ManifestGameEntry
                                {
                                    Name = line.Substring(0, line.Length - 1).Trim('"', '\'', ' ')
                                };
                                currentSection = null;
                                continue;
                            }

                            if (cur == null) continue;
                            string trimmed = line.Trim();
                            if (trimmed == "files:") { currentSection = "files"; continue; }
                            if (trimmed == "registry:") { currentSection = "registry"; continue; }
                            if (trimmed == "installDir:") { currentSection = "installDir"; continue; }
                            if (trimmed == "cloud:") { currentSection = "cloud"; continue; }
                            if (trimmed == "steam:") { currentSection = "steam"; continue; }

                            if (line.StartsWith("  ") && !line.StartsWith("    ") && trimmed.EndsWith(":"))
                            {
                                currentSection = trimmed.Substring(0, trimmed.Length - 1);
                                continue;
                            }

                            if (currentSection == "cloud")
                            {
                                int colonIdx = trimmed.IndexOf(':');
                                if (colonIdx > 0)
                                {
                                    string storeKey = trimmed.Substring(0, colonIdx).Trim().ToLowerInvariant();
                                    string storeVal = trimmed.Substring(colonIdx + 1).Trim().ToLowerInvariant();
                                    if (storeVal == "true" &&
                                        (storeKey == "steam" || storeKey == "epic" || storeKey == "gog" || storeKey == "origin" || storeKey == "uplay") &&
                                        !cur.CloudStores.Contains(storeKey))
                                    {
                                        cur.CloudStores.Add(storeKey);
                                    }
                                }
                            }
                            else if (currentSection == "installDir" && trimmed.EndsWith(":"))
                            {
                                string idir = trimmed.Substring(0, trimmed.Length - 1).Trim('"', '\'', ' ');
                                if (!string.IsNullOrEmpty(idir) && !idir.StartsWith("<") && !idir.Contains(":"))
                                {
                                    if (!cur.InstallDirs.Contains(idir, StringComparer.OrdinalIgnoreCase))
                                        cur.InstallDirs.Add(idir);
                                }
                            }
                            else if (currentSection == "files" && trimmed.EndsWith(":"))
                            {
                                string rawPath = trimmed.Substring(0, trimmed.Length - 1).Trim('"', '\'', ' ');
                                if (!string.IsNullOrEmpty(rawPath))
                                    cur.RawFiles.Add(rawPath);
                            }
                            else if (currentSection == "registry" && trimmed.EndsWith(":"))
                            {
                                string rawKey = trimmed.Substring(0, trimmed.Length - 1).Trim('"', '\'', ' ');
                                if (!string.IsNullOrEmpty(rawKey))
                                    cur.RawRegistry.Add(rawKey);
                            }
                        }
                        if (cur != null && !string.IsNullOrEmpty(cur.Name))
                            entries.Add(cur);
                    }

                    int maxThreads = (currentConfig != null && currentConfig.overrideMaxThreads)
                        ? Math.Max(1, Math.Min(2, Environment.ProcessorCount / 2))
                        : Math.Max(1, Environment.ProcessorCount);

                    var syncLock = new object();
                    var parallelOpts = new ParallelOptions { MaxDegreeOfParallelism = maxThreads };

                    Parallel.ForEach(entries, parallelOpts, entry =>
                    {
                        if (currentConfig != null && entry.CloudStores.Count > 0)
                        {
                            if (currentConfig.cloudExcludeSteam && entry.CloudStores.Contains("steam")) return;
                            if (currentConfig.cloudExcludeEpic && entry.CloudStores.Contains("epic")) return;
                            if (currentConfig.cloudExcludeGOG && entry.CloudStores.Contains("gog")) return;
                            if (currentConfig.cloudExcludeOrigin && entry.CloudStores.Contains("origin")) return;
                            if (currentConfig.cloudExcludeUplay && entry.CloudStores.Contains("uplay")) return;
                        }

                        var rawDetectedFiles = new List<string>();
                        foreach (var rawPathTemplate in entry.RawFiles)
                        {
                            string rawPath = rawPathTemplate;
                            if (rawPath.Contains("<osUserName>")) rawPath = rawPath.Replace("<osUserName>", userName);
                            if (rawPath.Contains("<winDocuments>")) rawPath = rawPath.Replace("<winDocuments>", docs);
                            if (rawPath.Contains("<winSavedGames>")) rawPath = rawPath.Replace("<winSavedGames>", savedGames);
                            if (rawPath.Contains("<winAppData>")) rawPath = rawPath.Replace("<winAppData>", appData);
                            if (rawPath.Contains("<winLocalAppData>")) rawPath = rawPath.Replace("<winLocalAppData>", localAppData);
                            if (rawPath.Contains("<winLocalAppDataLow>")) rawPath = rawPath.Replace("<winLocalAppDataLow>", localAppLow);
                            if (rawPath.Contains("<winProgramData>")) rawPath = rawPath.Replace("<winProgramData>", progData);
                            if (rawPath.Contains("<winPublic>")) rawPath = rawPath.Replace("<winPublic>", publicDir);
                            if (rawPath.Contains("<home>/Saved Games") || rawPath.Contains("<home>\\Saved Games"))
                            {
                                rawPath = rawPath.Replace("<home>/Saved Games", savedGames).Replace("<home>\\Saved Games", savedGames);
                            }
                            if (rawPath.Contains("<home>/AppData/LocalLow") || rawPath.Contains("<home>\\AppData\\LocalLow"))
                            {
                                rawPath = rawPath.Replace("<home>/AppData/LocalLow", localAppLow).Replace("<home>\\AppData\\LocalLow", localAppLow);
                            }
                            if (rawPath.Contains("<home>")) rawPath = rawPath.Replace("<home>", home);

                            rawPath = rawPath.Replace('/', '\\');

                            if (rawPath.Contains("<base>"))
                            {
                                var candidatesDirs = new List<string>(entry.InstallDirs);
                                if (!candidatesDirs.Contains(entry.Name, StringComparer.OrdinalIgnoreCase))
                                    candidatesDirs.Add(entry.Name);

                                foreach (var baseRoot in gameInstallBases)
                                {
                                    foreach (var idir in candidatesDirs)
                                    {
                                        string gameRoot = Path.Combine(baseRoot, idir);
                                        if (Directory.Exists(gameRoot))
                                        {
                                            string resolved = rawPath.Replace("<base>", gameRoot);
                                            CheckAndAddResolvedPath(resolved, rawDetectedFiles);
                                        }
                                    }
                                }
                            }
                            else if (rawPath.Contains("<storeUserId>"))
                            {
                                int idx = rawPath.IndexOf("<storeUserId>", StringComparison.OrdinalIgnoreCase);
                                if (idx >= 0)
                                {
                                    string prefixTpl = rawPath.Substring(0, idx).TrimEnd('\\');
                                    string suffix = rawPath.Substring(idx + "<storeUserId>".Length).TrimStart('\\');
                                    var prefixCandidates = new List<string>();
                                    if (prefixTpl.IndexOf("<root>\\userdata", StringComparison.OrdinalIgnoreCase) >= 0)
                                    {
                                        foreach (var ud in steamUserdataDirs)
                                        {
                                            string pfx = ReplaceCaseInsensitive(prefixTpl, "<root>\\userdata", ud);
                                            if (!prefixCandidates.Contains(pfx, StringComparer.OrdinalIgnoreCase))
                                                prefixCandidates.Add(pfx);
                                        }
                                    }
                                    else if (!string.IsNullOrEmpty(steamPath))
                                    {
                                        prefixCandidates.Add(prefixTpl.Replace("<root>", steamPath));
                                    }

                                    foreach (var prefix in prefixCandidates)
                                    {
                                        if (string.IsNullOrEmpty(prefix) || !Directory.Exists(prefix)) continue;
                                        try
                                        {
                                            foreach (var sub in Directory.GetDirectories(prefix))
                                            {
                                                string b = Path.GetFileName(sub);
                                                if (b == "0" || b == "anonymous") continue;
                                                string resolved = string.IsNullOrEmpty(suffix) ? sub : Path.Combine(sub, suffix);
                                                CheckAndAddResolvedPath(resolved, rawDetectedFiles);
                                            }
                                        }
                                        catch (Exception uex) { Log("Ошибка чтения Steam userdata (" + prefix + "): " + uex.Message); }
                                    }
                                }
                            }
                            else if (!rawPath.Contains("<") && !rawPath.Contains(">"))
                            {
                                CheckAndAddResolvedPath(rawPath, rawDetectedFiles);
                            }
                        }

                        var validFiles = new List<string>();
                        foreach (var f in rawDetectedFiles)
                        {
                            if (!IsPathExcluded(f, currentConfig) && !validFiles.Contains(f, StringComparer.OrdinalIgnoreCase))
                                validFiles.Add(f);
                        }

                        var validReg = new List<string>();
                        foreach (var rawKey in entry.RawRegistry)
                        {
                            string norm = NormalizeRegistryKey(rawKey);
                            if (!IsRegistryExcluded(norm, currentConfig) && RegistryKeyExists(norm) &&
                                !validReg.Contains(norm, StringComparer.OrdinalIgnoreCase))
                            {
                                validReg.Add(norm);
                            }
                        }

                        if (validFiles.Count == 0 && validReg.Count == 0) return;

                        var collapsed = CollapsePaths(validFiles);
                        var portablePaths = new List<string>();
                        foreach (var p in collapsed)
                        {
                            string port = ConvertToPortablePath(p);
                            if (!portablePaths.Contains(port, StringComparer.OrdinalIgnoreCase))
                                portablePaths.Add(port);
                        }

                        long totalBytes = 0;
                        int fileCount = 0;
                        CalculateGameSize(validFiles, currentConfig, out totalBytes, out fileCount);
                        if (fileCount == 0 && validReg.Count == 0) return;

                        string safeId = SanitizeFileName(entry.Name).ToLower().Replace(' ', '_').Replace(':', '_').Replace('-', '_');
                        bool already = currentConfig != null && currentConfig.items != null && currentConfig.items.Any(it =>
                            it.name.Equals(entry.Name, StringComparison.OrdinalIgnoreCase) ||
                            it.id.Equals(safeId, StringComparison.OrdinalIgnoreCase) ||
                            (it.paths != null && it.paths.Count > 0 && portablePaths.Count > 0 && it.paths.Any(ip => portablePaths.Any(pp => ip.Equals(pp, StringComparison.OrdinalIgnoreCase))))
                        );

                        var dg = new DetectedGame
                        {
                            id = safeId,
                            name = entry.Name,
                            totalBytes = totalBytes,
                            fileCount = fileCount,
                            paths = portablePaths,
                            registryKeys = validReg,
                            cloudStores = new List<string>(entry.CloudStores),
                            alreadyAdded = already,
                            isSelected = !already
                        };

                        lock (syncLock)
                        {
                            foundGames[entry.Name] = dg;
                        }
                    });
                }
                catch (Exception ex)
                {
                    Log("Ошибка парсинга манифеста: " + ex.Message);
                }
            }

            // 3. Автопоиск в стандартных папках сохранений (Saved Games, Documents\My Games)
            try
            {
                DiscoverStandardGameFolders(foundGames, currentConfig, home, docs, localAppData, appData);
            }
            catch (Exception ex)
            {
                Log("Ошибка сканирования стандартных папок: " + ex.Message);
            }

            return foundGames.Values.OrderBy(x => x.alreadyAdded).ThenBy(x => x.name).ToList();
        }

        private static string ConvertToPortablePath(string path, string localApp, string appData, string userProf)
        {
            return ConvertToPortablePath(path);
        }

        private static void CheckAndAddResolvedPath(string candidate, List<string> list)
        {
            if (string.IsNullOrEmpty(candidate)) return;
            try
            {
                if (candidate.Contains("*") || candidate.Contains("?"))
                {
                    string parent = Path.GetDirectoryName(candidate);
                    string pattern = Path.GetFileName(candidate);
                    if (!string.IsNullOrEmpty(parent) && Directory.Exists(parent))
                    {
                        var matches = Directory.GetFileSystemEntries(parent, pattern);
                        if (matches.Length > 0)
                        {
                            foreach (var m in matches)
                            {
                                if (!list.Contains(m, StringComparer.OrdinalIgnoreCase))
                                    list.Add(m);
                            }
                        }
                    }
                }
                else
                {
                    if (Directory.Exists(candidate) || File.Exists(candidate))
                    {
                        if (!list.Contains(candidate, StringComparer.OrdinalIgnoreCase))
                            list.Add(candidate);
                    }
                }
            }
            catch { }
        }

        private static bool RegistryKeyExists(string rawKey)
        {
            if (string.IsNullOrWhiteSpace(rawKey)) return false;
            string norm = NormalizeRegistryKey(rawKey);
            RegistryKey root = null;
            string sub = null;

            if (norm.StartsWith(@"HKEY_CURRENT_USER\", StringComparison.OrdinalIgnoreCase))
            {
                root = Registry.CurrentUser;
                sub = norm.Substring(@"HKEY_CURRENT_USER\".Length);
            }
            else if (norm.StartsWith(@"HKCU\", StringComparison.OrdinalIgnoreCase))
            {
                root = Registry.CurrentUser;
                sub = norm.Substring(@"HKCU\".Length);
            }
            else if (norm.StartsWith(@"HKEY_LOCAL_MACHINE\", StringComparison.OrdinalIgnoreCase))
            {
                root = Registry.LocalMachine;
                sub = norm.Substring(@"HKEY_LOCAL_MACHINE\".Length);
            }
            else if (norm.StartsWith(@"HKLM\", StringComparison.OrdinalIgnoreCase))
            {
                root = Registry.LocalMachine;
                sub = norm.Substring(@"HKLM\".Length);
            }

            if (root != null && !string.IsNullOrEmpty(sub))
            {
                try
                {
                    using (var k = root.OpenSubKey(sub))
                    {
                        return k != null;
                    }
                }
                catch { }
            }
            return false;
        }

        private static void CalculateGameSize(List<string> rawFiles, AppConfig cfg, out long totalBytes, out int fileCount)
        {
            totalBytes = 0;
            fileCount = 0;
            if (rawFiles == null || rawFiles.Count == 0) return;

            var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var item in rawFiles)
            {
                if (string.IsNullOrEmpty(item)) continue;
                try
                {
                    if (File.Exists(item))
                    {
                        if (visited.Add(item))
                        {
                            if (!IsPathExcluded(item, cfg))
                            {
                                totalBytes += new FileInfo(item).Length;
                                fileCount++;
                            }
                        }
                    }
                    else if (Directory.Exists(item))
                    {
                        var di = new DirectoryInfo(item);
                        foreach (var fi in SafeEnumerateFiles(di))
                        {
                            if (visited.Add(fi.FullName))
                            {
                                if (!IsPathExcluded(fi.FullName, cfg))
                                {
                                    totalBytes += fi.Length;
                                    fileCount++;
                                }
                            }
                        }
                    }
                }
                catch { }
            }
        }

        private static IEnumerable<FileInfo> SafeEnumerateFiles(DirectoryInfo root)
        {
            var stack = new Stack<DirectoryInfo>();
            stack.Push(root);

            while (stack.Count > 0)
            {
                var dir = stack.Pop();
                FileInfo[] files = null;
                try
                {
                    files = dir.GetFiles();
                }
                catch { }

                if (files != null)
                {
                    for (int i = 0; i < files.Length; i++)
                    {
                        yield return files[i];
                    }
                }

                DirectoryInfo[] subDirs = null;
                try
                {
                    subDirs = dir.GetDirectories();
                }
                catch { }

                if (subDirs != null)
                {
                    for (int i = 0; i < subDirs.Length; i++)
                    {
                        stack.Push(subDirs[i]);
                    }
                }
            }
        }

        private static void DiscoverStandardGameFolders(Dictionary<string, DetectedGame> foundGames, AppConfig currentConfig, string home, string docs, string localApp, string appData)
        {
            // 1. Saved Games (через Shell Known Folders API)
            string savedGamesDir = GetKnownSavedGamesPath();
            if (!string.IsNullOrEmpty(savedGamesDir) && Directory.Exists(savedGamesDir))
            {
                try
                {
                    foreach (var dir in Directory.GetDirectories(savedGamesDir))
                    {
                        string gName = Path.GetFileName(dir);
                        if (string.IsNullOrEmpty(gName) || foundGames.ContainsKey(gName)) continue;

                        long size = 0;
                        int count = 0;
                        var rawList = new List<string> { dir };
                        CalculateGameSize(rawList, currentConfig, out size, out count);
                        if (count == 0) continue;

                        string safeId = SanitizeFileName(gName).ToLower().Replace(' ', '_').Replace(':', '_').Replace('-', '_');
                        string portable = ConvertToPortablePath(dir);
                        bool already = currentConfig != null && currentConfig.items != null && currentConfig.items.Any(it =>
                            it.name.Equals(gName, StringComparison.OrdinalIgnoreCase) ||
                            it.id.Equals(safeId, StringComparison.OrdinalIgnoreCase) ||
                            (it.paths != null && it.paths.Any(ip => ip.Equals(portable, StringComparison.OrdinalIgnoreCase)))
                        );

                        foundGames[gName] = new DetectedGame
                        {
                            id = safeId,
                            name = gName,
                            totalBytes = size,
                            fileCount = count,
                            paths = new List<string> { portable },
                            registryKeys = new List<string>(),
                            alreadyAdded = already,
                            isSelected = !already
                        };
                    }
                }
                catch (Exception ex) { Log("Ошибка сканирования Saved Games: " + ex.Message); }
            }

            // 2. Documents\My Games (учитывает перенос Documents и OneDrive)
            string myGamesDir = !string.IsNullOrEmpty(docs) ? Path.Combine(docs, "My Games") : "";
            if (!string.IsNullOrEmpty(myGamesDir) && Directory.Exists(myGamesDir))
            {
                try
                {
                    foreach (var dir in Directory.GetDirectories(myGamesDir))
                    {
                        string gName = Path.GetFileName(dir);
                        if (string.IsNullOrEmpty(gName) || foundGames.ContainsKey(gName)) continue;

                        long size = 0;
                        int count = 0;
                        var rawList = new List<string> { dir };
                        CalculateGameSize(rawList, currentConfig, out size, out count);
                        if (count == 0) continue;

                        string safeId = SanitizeFileName(gName).ToLower().Replace(' ', '_').Replace(':', '_').Replace('-', '_');
                        string portable = ConvertToPortablePath(dir);
                        bool already = currentConfig != null && currentConfig.items != null && currentConfig.items.Any(it =>
                            it.name.Equals(gName, StringComparison.OrdinalIgnoreCase) ||
                            it.id.Equals(safeId, StringComparison.OrdinalIgnoreCase) ||
                            (it.paths != null && it.paths.Any(ip => ip.Equals(portable, StringComparison.OrdinalIgnoreCase)))
                        );

                        foundGames[gName] = new DetectedGame
                        {
                            id = safeId,
                            name = gName,
                            totalBytes = size,
                            fileCount = count,
                            paths = new List<string> { portable },
                            registryKeys = new List<string>(),
                            alreadyAdded = already,
                            isSelected = !already
                        };
                    }
                }
                catch (Exception ex) { Log("Ошибка сканирования Documents\\My Games: " + ex.Message); }
            }
        }

        public static List<string> CollapsePaths(List<string> filePaths)
        {
            if (filePaths == null || filePaths.Count == 0) return new List<string>();

            var result = new List<string>();
            var groups = filePaths
                .Where(f => !string.IsNullOrEmpty(f))
                .GroupBy(f => Path.GetDirectoryName(f), StringComparer.OrdinalIgnoreCase);

            foreach (var grp in groups)
            {
                string dir = grp.Key;
                if (string.IsNullOrEmpty(dir)) continue;

                var filesInGrp = grp.ToList();

                // 1. Проверяем, не является ли эта папка корнем установки игры
                // (содержит исполняемые файлы .exe или файлы эмуляторов/лаунчеров)
                bool isGameRoot = false;
                try
                {
                    if (Directory.Exists(dir))
                    {
                        if (Directory.GetFiles(dir, "*.exe").Length > 0 ||
                            File.Exists(Path.Combine(dir, "steam_emu.ini")) ||
                            File.Exists(Path.Combine(dir, "steam_api.dll")) ||
                            File.Exists(Path.Combine(dir, "steam_api64.dll")))
                        {
                            isGameRoot = true;
                        }
                    }
                }
                catch { }

                // Если папка содержит .exe или файлы игры — НИКОГДА не схлопываем её в целую папку!
                // Иначе программа скопирует все 30-50 ГБ игры! Оставляем файлы точечно.
                if (isGameRoot)
                {
                    result.AddRange(filesInGrp);
                    continue;
                }

                // 2. Для Steam userdata схлопываем до подпапки \remote
                int remoteIdx = dir.IndexOf(@"\remote\", StringComparison.OrdinalIgnoreCase);
                if (remoteIdx > 0)
                {
                    result.Add(dir.Substring(0, remoteIdx + 7));
                    continue;
                }
                if (dir.EndsWith(@"\remote", StringComparison.OrdinalIgnoreCase))
                {
                    result.Add(dir);
                    continue;
                }

                // 3. Если в папке всего 1-2 файла, но в самой папке на диске лежит намного больше других файлов,
                // не схлопываем всю папку, а сохраняем конкретные файлы.
                if (filesInGrp.Count <= 2)
                {
                    try
                    {
                        if (Directory.Exists(dir))
                        {
                            var allFiles = Directory.GetFiles(dir);
                            if (allFiles.Length > filesInGrp.Count)
                            {
                                result.AddRange(filesInGrp);
                                continue;
                            }
                        }
                    }
                    catch { }
                }

                // 4. Если это чистая папка сохранений (например, AppData/.../saves), схлопываем до папки
                result.Add(dir);
            }

            // Устраняем дублирование подпапок, если родительская папка уже включена
            var finalCollapsed = new List<string>();
            foreach (var p in result.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x.Length))
            {
                bool covered = false;
                foreach (var existing in finalCollapsed)
                {
                    if (Directory.Exists(existing) && (p.StartsWith(existing.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase) || p.Equals(existing, StringComparison.OrdinalIgnoreCase)))
                    {
                        covered = true;
                        break;
                    }
                }
                if (!covered)
                {
                    finalCollapsed.Add(p);
                }
            }

            return finalCollapsed.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        private class ObsAssetEntry
        {
            public string originalPath;
            public string portablePath;
            public string relBackupPath;
            public bool isDir;
        }

        private static readonly HashSet<string> ObsBuiltinPluginNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "obs-browser", "obs-websocket", "rtmp-services", "text-freetype2", "win-capture",
            "obs-ffmpeg", "obs-outputs", "obs-transitions", "obs-x264", "obs-qsv11",
            "obs-nvenc", "obs-text", "image-source", "win-dshow", "win-wasapi",
            "win-mf", "coreaudio-encoder", "vlc-video", "frontend-tools", "decklink",
            "obs-vst", "obs-filters", "obs-libfdk", "aja", "nv-filters",
            "obs-qsv11.dll", "obs-nvenc.dll", "obs-ffmpeg.dll", "obs-browser.dll",
            "obs-websocket.dll", "rtmp-services.dll", "text-freetype2.dll", "win-capture.dll",
            "obs-outputs.dll", "obs-transitions.dll", "obs-x264.dll", "obs-text.dll",
            "image-source.dll", "win-dshow.dll", "win-wasapi.dll", "win-mf.dll",
            "coreaudio-encoder.dll", "vlc-video.dll", "frontend-tools.dll", "decklink.dll",
            "decklink-captions.dll", "decklink-output-ui.dll", "obs-vst.dll", "obs-filters.dll",
            "obs-libfdk.dll", "aja-output-ui.dll", "aja.dll", "nv-filters.dll", "obs-webrtc.dll"
        };

        private static string GetObsInstallDirFromRegistry()
        {
            string[] regSubKeys = new string[] { @"SOFTWARE\OBS Studio", @"SOFTWARE\WOW6432Node\OBS Studio" };
            foreach (var sub in regSubKeys)
            {
                try
                {
                    using (var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(sub))
                    {
                        if (key != null)
                        {
                            string val = key.GetValue("") as string;
                            if (!string.IsNullOrEmpty(val) && Directory.Exists(val))
                            {
                                return val;
                            }
                        }
                    }
                }
                catch { }
            }
            return null;
        }

        private static List<string> GetObsConfigDirs(IEnumerable<string> rawPaths)
        {
            var dirs = new List<string>();
            if (rawPaths == null) return dirs;

            foreach (var rawPath in rawPaths)
            {
                if (string.IsNullOrWhiteSpace(rawPath)) continue;
                try
                {
                    string expanded = ExpandPortablePath(rawPath).TrimEnd('\\', '/');
                    if (!Directory.Exists(expanded)) continue;

                    string name = Path.GetFileName(expanded);
                    bool isObsDir = string.Equals(name, "obs-studio", StringComparison.OrdinalIgnoreCase)
                        || Directory.Exists(Path.Combine(expanded, "basic", "scenes"))
                        || File.Exists(Path.Combine(expanded, "global.ini"));

                    if (isObsDir && !dirs.Any(d => d.Equals(expanded, StringComparison.OrdinalIgnoreCase)))
                    {
                        dirs.Add(expanded);
                    }
                }
                catch { }
            }
            return dirs;
        }

        private static string ComputeObsRelBackupPath(string normalizedFullPath)
        {
            if (string.IsNullOrEmpty(normalizedFullPath)) return "";
            if (normalizedFullPath.StartsWith(@"\\"))
            {
                return Path.Combine("UNC", normalizedFullPath.Substring(2).TrimStart('\\'));
            }
            if (normalizedFullPath.Length >= 3 && char.IsLetter(normalizedFullPath[0]) && normalizedFullPath[1] == ':' && normalizedFullPath[2] == '\\')
            {
                string drive = char.ToUpperInvariant(normalizedFullPath[0]).ToString();
                string rest = normalizedFullPath.Substring(3).TrimStart('\\');
                return string.IsNullOrEmpty(rest) ? drive : Path.Combine(drive, rest);
            }
            return SanitizeFileName(normalizedFullPath);
        }

        private static bool IsSubPathOrEqual(string candidatePath, string parentDirNorm)
        {
            if (string.IsNullOrEmpty(candidatePath) || string.IsNullOrEmpty(parentDirNorm)) return false;
            string p = parentDirNorm.TrimEnd('\\');
            return candidatePath.Equals(p, StringComparison.OrdinalIgnoreCase)
                || candidatePath.StartsWith(p + "\\", StringComparison.OrdinalIgnoreCase);
        }

        private static void WalkObsJsonForAssets(
            object node,
            string parentKey,
            bool inSlideshowList,
            string obsConfigDirNorm,
            string obsInstallDirNorm,
            string winDirNorm,
            Dictionary<string, ObsAssetEntry> collected)
        {
            if (node == null) return;

            string strVal = node as string;
            if (strVal != null)
            {
                string raw = strVal.Trim().Trim('"');
                if (string.IsNullOrEmpty(raw)) return;

                string lower = raw.ToLowerInvariant();
                if (lower.StartsWith("http://") || lower.StartsWith("https://") ||
                    lower.StartsWith("rtmp://") || lower.StartsWith("rtmps://") ||
                    lower.StartsWith("udp://") || lower.StartsWith("tcp://") ||
                    lower.StartsWith("srt://") || lower.StartsWith("rist://"))
                {
                    return;
                }

                if (lower.StartsWith("file:///"))
                {
                    raw = raw.Substring(8);
                }

                string norm = raw.Replace('/', '\\');
                if (norm.Length < 3 || !char.IsLetter(norm[0]) || norm[1] != ':' || norm[2] != '\\')
                {
                    return;
                }

                try { norm = Path.GetFullPath(norm); } catch { }

                if (IsSubPathOrEqual(norm, obsConfigDirNorm) ||
                    IsSubPathOrEqual(norm, obsInstallDirNorm) ||
                    IsSubPathOrEqual(norm, winDirNorm))
                {
                    return;
                }

                if (collected.ContainsKey(norm)) return;

                try
                {
                    if (File.Exists(norm))
                    {
                        collected[norm] = new ObsAssetEntry
                        {
                            originalPath = norm,
                            portablePath = ConvertToPortablePath(norm),
                            relBackupPath = ComputeObsRelBackupPath(norm),
                            isDir = false
                        };
                    }
                    else if (Directory.Exists(norm) &&
                             (inSlideshowList ||
                              string.Equals(parentKey, "files", StringComparison.OrdinalIgnoreCase) ||
                              string.Equals(parentKey, "playlist", StringComparison.OrdinalIgnoreCase)))
                    {
                        collected[norm] = new ObsAssetEntry
                        {
                            originalPath = norm,
                            portablePath = ConvertToPortablePath(norm),
                            relBackupPath = ComputeObsRelBackupPath(norm),
                            isDir = true
                        };
                    }
                }
                catch { }
                return;
            }

            var dict = node as IDictionary<string, object>;
            if (dict != null)
            {
                foreach (var kvp in dict)
                {
                    bool childSlideshow = inSlideshowList ||
                        string.Equals(kvp.Key, "files", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(kvp.Key, "playlist", StringComparison.OrdinalIgnoreCase);
                    WalkObsJsonForAssets(kvp.Value, kvp.Key, childSlideshow, obsConfigDirNorm, obsInstallDirNorm, winDirNorm, collected);
                }
                return;
            }

            var list = node as System.Collections.IEnumerable;
            if (list != null)
            {
                foreach (var elem in list)
                {
                    WalkObsJsonForAssets(elem, parentKey, inSlideshowList, obsConfigDirNorm, obsInstallDirNorm, winDirNorm, collected);
                }
            }
        }

        private static List<ObsAssetEntry> CollectObsReferencedAssets(string obsConfigDir, string obsInstallDir = null)
        {
            var collected = new Dictionary<string, ObsAssetEntry>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrEmpty(obsConfigDir) || !Directory.Exists(obsConfigDir))
                return new List<ObsAssetEntry>();

            if (string.IsNullOrEmpty(obsInstallDir))
                obsInstallDir = GetObsInstallDirFromRegistry();

            string obsConfigNorm = obsConfigDir;
            try { obsConfigNorm = Path.GetFullPath(obsConfigDir).TrimEnd('\\'); } catch { }
            string obsInstallNorm = "";
            if (!string.IsNullOrEmpty(obsInstallDir))
            {
                try { obsInstallNorm = Path.GetFullPath(obsInstallDir).TrimEnd('\\'); } catch { obsInstallNorm = obsInstallDir.TrimEnd('\\'); }
            }
            string winDirNorm = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            try { if (!string.IsNullOrEmpty(winDirNorm)) winDirNorm = Path.GetFullPath(winDirNorm).TrimEnd('\\'); } catch { }

            var jsonFiles = new List<string>();
            try
            {
                string scenesDir = Path.Combine(obsConfigDir, "basic", "scenes");
                if (Directory.Exists(scenesDir))
                    jsonFiles.AddRange(Directory.GetFiles(scenesDir, "*.json", SearchOption.TopDirectoryOnly));
            }
            catch { }
            try
            {
                string pluginCfgDir = Path.Combine(obsConfigDir, "plugin_config");
                if (Directory.Exists(pluginCfgDir))
                    jsonFiles.AddRange(Directory.GetFiles(pluginCfgDir, "*.json", SearchOption.AllDirectories));
            }
            catch { }

            var js = new JavaScriptSerializer();
            js.MaxJsonLength = int.MaxValue;

            foreach (var jf in jsonFiles)
            {
                try
                {
                    string jsonText = File.ReadAllText(jf, Encoding.UTF8);
                    if (string.IsNullOrWhiteSpace(jsonText)) continue;
                    object root = js.DeserializeObject(jsonText);
                    WalkObsJsonForAssets(root, "", false, obsConfigNorm, obsInstallNorm, winDirNorm, collected);
                }
                catch { }
            }

            return collected.Values.OrderBy(a => a.originalPath, StringComparer.OrdinalIgnoreCase).ToList();
        }

        private static List<string> CollectObsThirdPartyPlugins(string obsConfigDir)
        {
            var plugins = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            try
            {
                string progDataPlugins = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "obs-studio", "plugins");
                if (Directory.Exists(progDataPlugins))
                {
                    foreach (var dir in Directory.GetDirectories(progDataPlugins))
                    {
                        string name = Path.GetFileName(dir);
                        if (!string.IsNullOrEmpty(name) && !ObsBuiltinPluginNames.Contains(name))
                            plugins.Add(name);
                    }
                }
            }
            catch { }

            if (!string.IsNullOrEmpty(obsConfigDir))
            {
                try
                {
                    string pluginCfgDir = Path.Combine(obsConfigDir, "plugin_config");
                    if (Directory.Exists(pluginCfgDir))
                    {
                        foreach (var dir in Directory.GetDirectories(pluginCfgDir))
                        {
                            string name = Path.GetFileName(dir);
                            if (!string.IsNullOrEmpty(name) && !ObsBuiltinPluginNames.Contains(name))
                                plugins.Add(name);
                        }
                    }
                }
                catch { }
            }

            try
            {
                string installDir = GetObsInstallDirFromRegistry();
                if (!string.IsNullOrEmpty(installDir))
                {
                    string binPlugins = Path.Combine(installDir, "obs-plugins", "64bit");
                    if (Directory.Exists(binPlugins))
                    {
                        foreach (var dll in Directory.GetFiles(binPlugins, "*.dll"))
                        {
                            string fn = Path.GetFileName(dll);
                            if (!string.IsNullOrEmpty(fn) && !ObsBuiltinPluginNames.Contains(fn))
                                plugins.Add(Path.GetFileNameWithoutExtension(dll));
                        }
                    }
                }
            }
            catch { }

            return plugins.OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToList();
        }

        private static void BackupObsAssets(BackupItem item, string targetDir, AppConfig cfg, ref int filesCopied, ref long itemBytes)
        {
            var obsConfigDirs = GetObsConfigDirs(item != null ? item.paths : null);
            if (obsConfigDirs.Count == 0) return;

            var allAssets = new Dictionary<string, ObsAssetEntry>(StringComparer.OrdinalIgnoreCase);
            var allPlugins = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var obsDir in obsConfigDirs)
            {
                foreach (var asset in CollectObsReferencedAssets(obsDir))
                {
                    if (!allAssets.ContainsKey(asset.originalPath))
                        allAssets[asset.originalPath] = asset;
                }
                foreach (var pl in CollectObsThirdPartyPlugins(obsDir))
                {
                    allPlugins.Add(pl);
                }
            }

            string assetsRoot = Path.Combine(targetDir, "_obs_assets");
            var savedAssets = new List<Dictionary<string, object>>();

            foreach (var asset in allAssets.Values)
            {
                if (cfg != null && IsPathExcluded(asset.originalPath, cfg))
                {
                    Log(string.Format("[OBS][Исключение] Пропущен медиафайл: {0}", asset.originalPath));
                    continue;
                }

                string destPath = Path.Combine(assetsRoot, asset.relBackupPath);
                try
                {
                    if (asset.isDir)
                    {
                        if (Directory.Exists(asset.originalPath))
                        {
                            long dirBytes = CopyDirectorySmart(asset.originalPath, destPath, ref filesCopied, cfg);
                            itemBytes += dirBytes;
                            savedAssets.Add(new Dictionary<string, object>
                            {
                                { "originalPath", asset.originalPath },
                                { "portablePath", asset.portablePath },
                                { "relBackupPath", asset.relBackupPath },
                                { "isDir", true }
                            });
                        }
                    }
                    else
                    {
                        if (File.Exists(asset.originalPath))
                        {
                            var fi = new FileInfo(asset.originalPath);
                            bool needCopy = true;
                            if (File.Exists(destPath))
                            {
                                var destFi = new FileInfo(destPath);
                                if (destFi.Length == fi.Length && destFi.LastWriteTimeUtc >= fi.LastWriteTimeUtc)
                                    needCopy = false;
                            }
                            if (needCopy)
                            {
                                if (CopyFileWithRetry(asset.originalPath, destPath))
                                    filesCopied++;
                            }
                            itemBytes += fi.Length;
                            savedAssets.Add(new Dictionary<string, object>
                            {
                                { "originalPath", asset.originalPath },
                                { "portablePath", asset.portablePath },
                                { "relBackupPath", asset.relBackupPath },
                                { "isDir", false }
                            });
                        }
                    }
                }
                catch (Exception ex)
                {
                    Log(string.Format("[OBS] Ошибка копирования ресурса {0}: {1}", asset.originalPath, ex.Message));
                }
            }

            var pluginList = allPlugins.OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToList();

            try
            {
                var mapData = new Dictionary<string, object>();
                mapData["sourceUserProfile"] = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                mapData["assets"] = savedAssets;
                mapData["thirdPartyPlugins"] = pluginList;
                var js = new JavaScriptSerializer();
                js.MaxJsonLength = int.MaxValue;
                File.WriteAllText(Path.Combine(targetDir, "_obs_assets_map.json"), js.Serialize(mapData), Encoding.UTF8);
            }
            catch (Exception ex)
            {
                Log("[OBS] Ошибка записи _obs_assets_map.json: " + ex.Message);
            }

            if (pluginList.Count > 0)
            {
                try
                {
                    bool isEn = I18n.CurrentLanguage == "en";
                    var sb = new StringBuilder();
                    sb.AppendLine(isEn ? "OBS Studio — Detected Third-Party Plugins" : "OBS Studio — Обнаруженные сторонние плагины");
                    sb.AppendLine("============================================================");
                    sb.AppendLine(isEn
                        ? "After reinstalling Windows and OBS Studio, reinstall these plugins so your scenes and sources work properly:"
                        : "После переустановки Windows и OBS Studio установите заново следующие плагины, чтобы все сцены и источники работали корректно:");
                    sb.AppendLine();
                    foreach (var pl in pluginList)
                    {
                        sb.AppendLine("  - " + pl);
                    }
                    File.WriteAllText(Path.Combine(targetDir, "OBS_PLUGINS.txt"), sb.ToString(), Encoding.UTF8);
                }
                catch { }
            }

            Log(string.Format("[OBS] Сохранено внешних медиафайлов/ресурсов: {0}, сторонних плагинов: {1}", savedAssets.Count, pluginList.Count));
        }

        private static string ApplyRedirects(string expandedPath, AppConfig cfg, bool isRestore)
        {
            if (string.IsNullOrWhiteSpace(expandedPath) || cfg == null || cfg.redirects == null || cfg.redirects.Count == 0)
                return expandedPath;

            string normTarget = expandedPath.Replace('/', '\\');
            var candidates = new List<Tuple<string, string>>();
            foreach (var rule in cfg.redirects)
            {
                if (rule == null || string.IsNullOrWhiteSpace(rule.source) || string.IsNullOrWhiteSpace(rule.target)) continue;
                string srcNorm = ExpandPortablePath(rule.source).Replace('/', '\\').TrimEnd('\\');
                string dstNorm = ExpandPortablePath(rule.target).Replace('/', '\\').TrimEnd('\\');
                if (string.IsNullOrEmpty(srcNorm) || string.IsNullOrEmpty(dstNorm)) continue;
                if (srcNorm.Equals(dstNorm, StringComparison.OrdinalIgnoreCase)) continue;

                string fromPrefix = (isRestore && cfg.reverseRedirectsOnRestore) ? dstNorm : srcNorm;
                string toPrefix = (isRestore && cfg.reverseRedirectsOnRestore) ? srcNorm : dstNorm;
                candidates.Add(new Tuple<string, string>(fromPrefix, toPrefix));
            }

            foreach (var cand in candidates.OrderByDescending(c => c.Item1.Length))
            {
                if (HasPathPrefix(normTarget, cand.Item1))
                {
                    string rem = normTarget.Substring(cand.Item1.Length);
                    string redirected = cand.Item2 + rem;
                    Log(string.Format(
                        isRestore && cfg.reverseRedirectsOnRestore ? "[Обратное перенаправление] {0} -> {1}" : "[Перенаправление] {0} -> {1}",
                        normTarget, redirected));
                    return redirected;
                }
            }
            return expandedPath;
        }

        private static string RemapLegacyCrossPcPath(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return path;
            string norm = path.Replace('/', '\\');

            // 1. Если путь указывает на C:\Users\<ДругоеИмя>\... которого нет на этом ПК — переносим в KnownFolders текущего ПК
            var userMatch = System.Text.RegularExpressions.Regex.Match(norm, @"^[A-Za-z]:\\Users\\([^\\]+)(?:\\(.*))?$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (userMatch.Success)
            {
                string oldUser = userMatch.Groups[1].Value;
                string rest = userMatch.Groups[2].Value ?? "";
                if (!oldUser.Equals("Public", StringComparison.OrdinalIgnoreCase) &&
                    !oldUser.Equals("Default", StringComparison.OrdinalIgnoreCase) &&
                    !oldUser.Equals("All Users", StringComparison.OrdinalIgnoreCase))
                {
                    string oldProfRoot = norm.Substring(0, norm.Length - rest.Length).TrimEnd('\\');
                    string curProf = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                    if (!string.IsNullOrEmpty(curProf) && !oldProfRoot.Equals(curProf, StringComparison.OrdinalIgnoreCase) && !Directory.Exists(oldProfRoot))
                    {
                        if (rest.StartsWith("Documents\\", StringComparison.OrdinalIgnoreCase) || rest.Equals("Documents", StringComparison.OrdinalIgnoreCase))
                        {
                            string tail = rest.Length > "Documents".Length ? rest.Substring("Documents".Length) : "";
                            return GetKnownDocumentsPath() + tail;
                        }
                        if (rest.StartsWith("Saved Games\\", StringComparison.OrdinalIgnoreCase) || rest.Equals("Saved Games", StringComparison.OrdinalIgnoreCase))
                        {
                            string tail = rest.Length > "Saved Games".Length ? rest.Substring("Saved Games".Length) : "";
                            return GetKnownSavedGamesPath() + tail;
                        }
                        if (rest.StartsWith(@"AppData\Roaming\", StringComparison.OrdinalIgnoreCase) || rest.Equals(@"AppData\Roaming", StringComparison.OrdinalIgnoreCase))
                        {
                            string tail = rest.Length > @"AppData\Roaming".Length ? rest.Substring(@"AppData\Roaming".Length) : "";
                            return Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData) + tail;
                        }
                        if (rest.StartsWith(@"AppData\LocalLow\", StringComparison.OrdinalIgnoreCase) || rest.Equals(@"AppData\LocalLow", StringComparison.OrdinalIgnoreCase))
                        {
                            string tail = rest.Length > @"AppData\LocalLow".Length ? rest.Substring(@"AppData\LocalLow".Length) : "";
                            return GetKnownLocalAppDataLowPath() + tail;
                        }
                        if (rest.StartsWith(@"AppData\Local\", StringComparison.OrdinalIgnoreCase) || rest.Equals(@"AppData\Local", StringComparison.OrdinalIgnoreCase))
                        {
                            string tail = rest.Length > @"AppData\Local".Length ? rest.Substring(@"AppData\Local".Length) : "";
                            return Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData) + tail;
                        }
                        return string.IsNullOrEmpty(rest) ? curProf : Path.Combine(curProf, rest);
                    }
                }
            }

            // 2. Если путь указывает на чужую папку Steam userdata\<id>\... которого нет на этом ПК — переносим в активный SteamID3
            var steamMatch = System.Text.RegularExpressions.Regex.Match(norm, @"^.*\\userdata\\(\d+)(?:\\(.*))?$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (steamMatch.Success)
            {
                string oldUid = steamMatch.Groups[1].Value;
                string rest = steamMatch.Groups[2].Value ?? "";
                string steamPath = GetSteamInstallPath();
                string curUid = GetActiveSteamUserId(steamPath);
                if (!string.IsNullOrEmpty(steamPath) && !string.IsNullOrEmpty(curUid))
                {
                    string oldUserDir = norm.Substring(0, norm.Length - rest.Length).TrimEnd('\\');
                    if (!Directory.Exists(oldUserDir) || !oldUid.Equals(curUid, StringComparison.OrdinalIgnoreCase))
                    {
                        string targetBase = Path.Combine(steamPath, "userdata", curUid);
                        return string.IsNullOrEmpty(rest) ? targetBase : Path.Combine(targetBase, rest);
                    }
                }
            }

            return path;
        }

        private static string ResolveRestoreTargetPath(string targetPath, AppConfig cfg, string itemName, out bool shouldSkip)
        {
            shouldSkip = false;
            if (string.IsNullOrWhiteSpace(targetPath))
            {
                shouldSkip = true;
                return targetPath;
            }

            targetPath = ExpandPortablePath(targetPath);
            targetPath = RemapLegacyCrossPcPath(targetPath);
            targetPath = ApplyRedirects(targetPath, cfg, true);

            string driveRoot = Path.GetPathRoot(targetPath);
            if (!string.IsNullOrEmpty(driveRoot) && !Directory.Exists(driveRoot))
            {
                bool redirected = false;
                foreach (var drive in DriveInfo.GetDrives().Where(d => d.IsReady))
                {
                    string candidate = drive.Name.TrimEnd('\\') + targetPath.Substring(driveRoot.TrimEnd('\\').Length);
                    if (Directory.Exists(candidate) || Directory.Exists(Path.GetDirectoryName(candidate)))
                    {
                        Log(string.Format("Диск {0} не найден. Перенаправлено на: {1}", driveRoot, candidate));
                        targetPath = candidate;
                        redirected = true;
                        break;
                    }
                }
                if (!redirected && !Directory.Exists(driveRoot))
                {
                    Log(string.Format("Диск {0} отсутствует для «{1}». Используйте «ИНСТРУКЦИЯ_КУДА_КИДАТЬ.txt».", driveRoot, itemName));
                    shouldSkip = true;
                }
            }

            return targetPath;
        }

        private static string ReplaceCaseInsensitive(string input, string search, string replacement)
        {
            if (string.IsNullOrEmpty(input) || string.IsNullOrEmpty(search)) return input;
            var sb = new StringBuilder(input.Length);
            int idx = 0;
            while (true)
            {
                int found = input.IndexOf(search, idx, StringComparison.OrdinalIgnoreCase);
                if (found < 0)
                {
                    sb.Append(input, idx, input.Length - idx);
                    break;
                }
                sb.Append(input, idx, found - idx);
                sb.Append(replacement);
                idx = found + search.Length;
            }
            return sb.ToString();
        }

        private static void RestoreObsAssets(BackupItem item, string backupDir, AppConfig cfg)
        {
            string mapPath = Path.Combine(backupDir, "_obs_assets_map.json");
            if (!File.Exists(mapPath)) return;

            try
            {
                var js = new JavaScriptSerializer();
                js.MaxJsonLength = int.MaxValue;
                var mapData = js.Deserialize<Dictionary<string, object>>(File.ReadAllText(mapPath, Encoding.UTF8));
                if (mapData == null) return;

                string sourceUserProfile = mapData.ContainsKey("sourceUserProfile") && mapData["sourceUserProfile"] != null
                    ? mapData["sourceUserProfile"].ToString()
                    : "";
                string currentUserProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                bool userProfileChanged = !string.IsNullOrEmpty(sourceUserProfile) &&
                    !string.IsNullOrEmpty(currentUserProfile) &&
                    !sourceUserProfile.Equals(currentUserProfile, StringComparison.OrdinalIgnoreCase);

                string assetsRoot = Path.Combine(backupDir, "_obs_assets");
                int restoredCount = 0;

                if (mapData.ContainsKey("assets") && mapData["assets"] is System.Collections.IEnumerable)
                {
                    foreach (var obj in (System.Collections.IEnumerable)mapData["assets"])
                    {
                        var entry = obj as IDictionary<string, object>;
                        if (entry == null) continue;

                        string originalPath = entry.ContainsKey("originalPath") && entry["originalPath"] != null ? entry["originalPath"].ToString() : "";
                        string portablePath = entry.ContainsKey("portablePath") && entry["portablePath"] != null ? entry["portablePath"].ToString() : "";
                        string relBackupPath = entry.ContainsKey("relBackupPath") && entry["relBackupPath"] != null ? entry["relBackupPath"].ToString() : "";
                        bool isDir = entry.ContainsKey("isDir") && entry["isDir"] is bool && (bool)entry["isDir"];

                        if (string.IsNullOrEmpty(relBackupPath)) continue;
                        string srcPath = Path.Combine(assetsRoot, relBackupPath);

                        string destPath = originalPath;
                        if (!string.IsNullOrEmpty(portablePath) &&
                            (userProfileChanged || portablePath.IndexOf('%') >= 0))
                        {
                            destPath = ExpandPortablePath(portablePath);
                        }

                        bool shouldSkip;
                        destPath = ResolveRestoreTargetPath(destPath, cfg, item != null ? item.name : "OBS Studio", out shouldSkip);
                        if (shouldSkip || string.IsNullOrEmpty(destPath)) continue;

                        if (isDir)
                        {
                            if (Directory.Exists(srcPath))
                            {
                                int dummy = 0;
                                CopyDirectorySmart(srcPath, destPath, ref dummy);
                                restoredCount++;
                            }
                        }
                        else
                        {
                            if (File.Exists(srcPath))
                            {
                                string parentDir = Path.GetDirectoryName(destPath);
                                if (!string.IsNullOrEmpty(parentDir) && !Directory.Exists(parentDir))
                                    Directory.CreateDirectory(parentDir);
                                if (CopyFileWithRetry(srcPath, destPath))
                                    restoredCount++;
                            }
                        }
                    }
                }

                if (userProfileChanged && item != null && item.paths != null)
                {
                    string oldSlash = sourceUserProfile.Replace('\\', '/');
                    string newSlash = currentUserProfile.Replace('\\', '/');
                    string oldEscaped = sourceUserProfile.Replace("\\", "\\\\");
                    string newEscaped = currentUserProfile.Replace("\\", "\\\\");

                    foreach (var rawPath in item.paths)
                    {
                        bool shouldSkip;
                        string resolvedCfgDir = ResolveRestoreTargetPath(rawPath, cfg, item.name, out shouldSkip);
                        if (shouldSkip || string.IsNullOrEmpty(resolvedCfgDir) || !Directory.Exists(resolvedCfgDir)) continue;

                        var jsonDirs = new List<string>
                        {
                            Path.Combine(resolvedCfgDir, "basic", "scenes"),
                            Path.Combine(resolvedCfgDir, "plugin_config")
                        };

                        foreach (var jd in jsonDirs)
                        {
                            if (!Directory.Exists(jd)) continue;
                            SearchOption opt = jd.EndsWith("scenes", StringComparison.OrdinalIgnoreCase)
                                ? SearchOption.TopDirectoryOnly
                                : SearchOption.AllDirectories;
                            foreach (var jf in Directory.GetFiles(jd, "*.json", opt))
                            {
                                try
                                {
                                    string content = File.ReadAllText(jf, Encoding.UTF8);
                                    string updated = ReplaceCaseInsensitive(content, oldSlash, newSlash);
                                    updated = ReplaceCaseInsensitive(updated, oldEscaped, newEscaped);
                                    updated = ReplaceCaseInsensitive(updated, sourceUserProfile, currentUserProfile);
                                    if (!string.Equals(content, updated, StringComparison.Ordinal))
                                    {
                                        File.WriteAllText(jf, updated, new UTF8Encoding(false));
                                    }
                                }
                                catch { }
                            }
                        }
                    }
                }

                Log(string.Format("[OBS] Восстановлено внешних медиафайлов/ресурсов: {0}", restoredCount));
            }
            catch (Exception ex)
            {
                Log("[OBS] Ошибка восстановления внешних ресурсов: " + ex.Message);
            }
        }

        public static void PerformBackup(AppConfig cfg, Action<string, int> progress = null)
        {
            if (cfg == null)
            {
                Log("PerformBackup: передан пустой конфиг, операция отменена.");
                return;
            }

            System.Threading.Mutex backupMutex = null;
            bool mutexAcquired = false;
            try
            {
                backupMutex = new System.Threading.Mutex(false, @"Local\ClearCore_Backup_Mutex");
                try
                {
                    mutexAcquired = backupMutex.WaitOne(0, false);
                }
                catch (System.Threading.AbandonedMutexException ex)
                {
                    mutexAcquired = true;
                    Log("Предыдущий процесс бэкапа завершился аварийно (AbandonedMutex): " + ex.Message);
                }

                if (!mutexAcquired)
                {
                    Log("Бэкап уже выполняется в другом экземпляре ClearCore — дублирующий запуск пропущен.");
                    return;
                }

                PerformBackupCore(cfg, progress);
            }
            finally
            {
                if (mutexAcquired && backupMutex != null)
                {
                    try { backupMutex.ReleaseMutex(); }
                    catch (Exception mex) { Log("Ошибка освобождения мьютекса бэкапа: " + mex.Message); }
                }
                if (backupMutex != null)
                {
                    try { backupMutex.Close(); }
                    catch (Exception cex) { Log("Ошибка закрытия мьютекса бэкапа: " + cex.Message); }
                }
            }
        }

        private sealed class ArchiveBaselineState
        {
            public string fullArchive { get; set; }
            public int diffCount { get; set; }
            public Dictionary<string, string> files { get; set; }
            public ArchiveBaselineState() { files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); }
        }

        private static Dictionary<string, List<string>> LoadManifestCloudStoresMap()
        {
            var map = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            try
            {
                string manifestPath = GetManifestFilePath();
                if (!File.Exists(manifestPath)) return map;

                string curGame = null;
                string curSection = null;
                var curStores = new List<string>();

                using (var sr = new StreamReader(manifestPath, Encoding.UTF8))
                {
                    string line;
                    while ((line = sr.ReadLine()) != null)
                    {
                        if (line.Length == 0 || line.StartsWith("#")) continue;
                        if (line[0] != ' ' && line.EndsWith(":"))
                        {
                            if (!string.IsNullOrEmpty(curGame) && curStores.Count > 0)
                                map[curGame] = new List<string>(curStores);
                            curGame = line.Substring(0, line.Length - 1).Trim('"', '\'', ' ');
                            curSection = null;
                            curStores.Clear();
                            continue;
                        }
                        string trimmed = line.Trim();
                        if (trimmed == "cloud:") { curSection = "cloud"; continue; }
                        if (line.StartsWith("  ") && !line.StartsWith("    ") && trimmed.EndsWith(":"))
                        {
                            curSection = trimmed.Substring(0, trimmed.Length - 1);
                            continue;
                        }
                        if (curSection == "cloud")
                        {
                            int ci = trimmed.IndexOf(':');
                            if (ci > 0)
                            {
                                string sk = trimmed.Substring(0, ci).Trim().ToLowerInvariant();
                                string sv = trimmed.Substring(ci + 1).Trim().ToLowerInvariant();
                                if (sv == "true" && (sk == "steam" || sk == "epic" || sk == "gog" || sk == "origin" || sk == "uplay") &&
                                    !curStores.Contains(sk))
                                {
                                    curStores.Add(sk);
                                }
                            }
                        }
                    }
                    if (!string.IsNullOrEmpty(curGame) && curStores.Count > 0)
                        map[curGame] = new List<string>(curStores);
                }
            }
            catch (Exception ex)
            {
                Log("Ошибка загрузки карты облачных магазинов из манифеста: " + ex.Message);
            }
            return map;
        }

        private static bool ShouldSkipByCloudExclude(BackupItem item, AppConfig cfg, ref Dictionary<string, List<string>> lazyManifestCloudMap)
        {
            if (item == null || cfg == null) return false;
            if (!cfg.cloudExcludeSteam && !cfg.cloudExcludeEpic && !cfg.cloudExcludeGOG &&
                !cfg.cloudExcludeOrigin && !cfg.cloudExcludeUplay)
                return false;

            List<string> stores = item.cloudStores;
            if ((stores == null || stores.Count == 0) && string.Equals(item.type, "Game", StringComparison.OrdinalIgnoreCase))
            {
                if (lazyManifestCloudMap == null)
                    lazyManifestCloudMap = LoadManifestCloudStoresMap();
                List<string> mapped;
                if (lazyManifestCloudMap.TryGetValue(item.name ?? "", out mapped))
                    stores = mapped;
            }

            if (stores == null || stores.Count == 0) return false;

            if (cfg.cloudExcludeSteam && stores.Contains("steam")) return true;
            if (cfg.cloudExcludeEpic && stores.Contains("epic")) return true;
            if (cfg.cloudExcludeGOG && stores.Contains("gog")) return true;
            if (cfg.cloudExcludeOrigin && stores.Contains("origin")) return true;
            if (cfg.cloudExcludeUplay && stores.Contains("uplay")) return true;
            return false;
        }

        private static bool DoesItemExistInLatestArchives(string archivesDir, string section, string safeName)
        {
            try
            {
                if (!Directory.Exists(archivesDir)) return false;
                string prefix = (section + "/" + safeName + "/").Replace('\\', '/');
                var fullZips = Directory.GetFiles(archivesDir, "Backup_2*.zip")
                    .Select(f => new FileInfo(f))
                    .OrderByDescending(f => f.LastWriteTimeUtc)
                    .ToList();
                foreach (var zf in fullZips)
                {
                    using (var za = ZipFile.OpenRead(zf.FullName))
                    {
                        foreach (var e in za.Entries)
                        {
                            if (e.FullName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                            {
                                string fn = Path.GetFileName(e.FullName);
                                if (!string.IsNullOrEmpty(fn) && !fn.StartsWith("_meta") && !fn.EndsWith(".bat") && !fn.EndsWith(".txt"))
                                    return true;
                            }
                        }
                    }
                    break;
                }
            }
            catch (Exception ex)
            {
                Log("Ошибка проверки наличия элемента в архиве: " + ex.Message);
            }
            return false;
        }

        private static void PerformBackupCore(AppConfig cfg, Action<string, int> progress = null)
        {
            Log("=== ЗАПУСК РЕЗЕРВНОГО КОПИРОВАНИЯ ===");
            string storageRoot = GetStorageRoot(cfg);
            string writeErr;
            if (!IsDirectoryWritable(storageRoot, out writeErr))
            {
                Log(string.Format("ОШИБКА: Папка бэкапов недоступна для записи ({0}): {1}", storageRoot, writeErr));
                return;
            }

            string format = string.IsNullOrEmpty(cfg.backupFormat)
                ? (cfg.createZipArchive ? "both" : "simple")
                : cfg.backupFormat.Trim().ToLowerInvariant();
            if (format != "simple" && format != "zip" && format != "both") format = "both";
            bool saveFolders = (format == "simple" || format == "both");
            bool createZip = (format == "zip" || format == "both");
            string archivesDir = Path.Combine(storageRoot, "Archives");
            string stageRoot = saveFolders ? storageRoot : Path.Combine(storageRoot, "_zip_stage_" + Guid.NewGuid().ToString("N"));

            try
            {
                if (!saveFolders && !Directory.Exists(stageRoot))
                    Directory.CreateDirectory(stageRoot);

                int total = cfg.items.Count > 0 ? cfg.items.Count : 1;
                int current = 0;
                long overallBytes = 0;
                int backedUpCount = 0;
                Dictionary<string, List<string>> lazyCloudMap = null;

                foreach (var item in cfg.items)
                {
                    current++;
                    if (!item.enabled)
                    {
                        if (progress != null) progress(string.Format(I18n.CurrentLanguage == "en" ? "Skipping: {0} (disabled)" : "Пропуск: {0} (отключено)", item.name), (current * 100) / total);
                        continue;
                    }

                    if (ShouldSkipByCloudExclude(item, cfg, ref lazyCloudMap))
                    {
                        Log(string.Format("[Облачное исключение] Пропуск «{0}»: игра использует облачные сохранения отключённого магазина.", item.name));
                        if (progress != null) progress(string.Format(I18n.CurrentLanguage == "en" ? "Skipping: {0} (cloud)" : "Пропуск: {0} (облако)", item.name), (current * 100) / total);
                        continue;
                    }

                    if (progress != null) progress(string.Format(I18n.CurrentLanguage == "en" ? "Backing up: {0}..." : "Бэкап: {0}...", item.name), (current * 100) / total);

                    string safeName = SanitizeFileName(item.name);
                    string targetDir = Path.Combine(stageRoot, item.type + "s", safeName);
                    string persistentDir = Path.Combine(storageRoot, item.type + "s", safeName);

                    // Режим onlyConstructive: пропустить, если на диске данные удалены, чтобы сохранить бэкап
                    if (cfg.onlyConstructive)
                    {
                        bool hasPriorBackup = false;
                        int priorCount = 0;
                        try
                        {
                            if (Directory.Exists(persistentDir))
                            {
                                var existingFiles = Directory.GetFiles(persistentDir, "*.*", SearchOption.AllDirectories)
                                    .Where(f => !Path.GetFileName(f).StartsWith("_meta") && !f.EndsWith(".bat") && !f.EndsWith(".txt"))
                                    .ToList();
                                priorCount = existingFiles.Count;
                                hasPriorBackup = priorCount > 0;
                            }
                            else if (!saveFolders && DoesItemExistInLatestArchives(archivesDir, item.type + "s", safeName))
                            {
                                hasPriorBackup = true;
                                priorCount = 1;
                            }

                            if (hasPriorBackup)
                            {
                                int liveCount = 0;
                                foreach (var rp in item.paths)
                                {
                                    string exp = ApplyRedirects(ExpandPortablePath(rp), cfg, false);
                                    if (File.Exists(exp))
                                    {
                                        if (!IsPathExcluded(exp, cfg)) liveCount++;
                                    }
                                    else if (Directory.Exists(exp))
                                    {
                                        foreach (var fi in SafeEnumerateFiles(new DirectoryInfo(exp)))
                                        {
                                            if (!IsPathExcluded(fi.FullName, cfg)) { liveCount++; break; }
                                        }
                                    }
                                }

                                int liveRegCount = 0;
                                if (item.registryKeys != null)
                                {
                                    foreach (var rk in item.registryKeys)
                                    {
                                        if (!IsRegistryExcluded(rk, cfg) && RegistryKeyExists(rk))
                                            liveRegCount++;
                                    }
                                }

                                if (liveCount == 0 && liveRegCount == 0)
                                {
                                    Log(string.Format("[onlyConstructive] Пропуск «{0}»: исходные файлы и ключи реестра на диске отсутствуют/удалены. Существующая резервная копия ({1} файлов) сохранена без изменений.", item.name, priorCount));
                                    if (progress != null) progress(string.Format(I18n.CurrentLanguage == "en" ? "Skipping: {0} (backup preserved)" : "Пропуск: {0} (сохранена копия)", item.name), (current * 100) / total);
                                    continue;
                                }
                            }
                        }
                        catch (Exception ocex)
                        {
                            Log(string.Format("[onlyConstructive] Предупреждение проверки для «{0}»: {1}", item.name, ocex.Message));
                        }
                    }

                    if (!Directory.Exists(targetDir)) Directory.CreateDirectory(targetDir);

                    long itemBytes = 0;
                    int filesCopied = 0;

                    // 1. Метаданные
                    try
                    {
                        var meta = new Dictionary<string, object>();
                        meta["name"] = item.name;
                        meta["type"] = item.type;
                        meta["id"] = item.id;
                        meta["paths"] = item.paths;
                        meta["registryKeys"] = item.registryKeys;
                        meta["timestamp"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                        string metaJson = new JavaScriptSerializer().Serialize(meta);
                        File.WriteAllText(Path.Combine(targetDir, "_meta.json"), metaJson, Encoding.UTF8);
                    }
                    catch (Exception mex)
                    {
                        Log(string.Format("Ошибка записи _meta.json для {0}: {1}", item.name, mex.Message));
                    }

                    // 2. Копирование файлов и папок (с учётом перенаправлений и расширенных токенов)
                    foreach (var rawPath in item.paths)
                    {
                        string expanded = ApplyRedirects(ExpandPortablePath(rawPath), cfg, false);

                        if (File.Exists(expanded))
                        {
                            if (IsPathExcluded(expanded, cfg))
                            {
                                Log(string.Format("[Исключение] Пропущен файл: {0}", expanded));
                                continue;
                            }

                            try
                            {
                                var fi = new FileInfo(expanded);
                                string destFile = Path.Combine(targetDir, fi.Name);
                                bool needCopy = true;

                                if (File.Exists(destFile))
                                {
                                    var destFi = new FileInfo(destFile);
                                    if (destFi.Length == fi.Length && destFi.LastWriteTimeUtc >= fi.LastWriteTimeUtc)
                                    {
                                        needCopy = false;
                                    }
                                }

                                if (needCopy)
                                {
                                    if (CopyFileWithRetry(expanded, destFile))
                                        filesCopied++;
                                }
                                itemBytes += fi.Length;
                            }
                            catch (Exception ex)
                            {
                                Log(string.Format("Ошибка копирования файла {0}: {1}", expanded, ex.Message));
                            }
                        }
                        else if (Directory.Exists(expanded))
                        {
                            if (IsPathExcluded(expanded, cfg))
                            {
                                Log(string.Format("[Исключение] Пропущена папка: {0}", expanded));
                                continue;
                            }

                            try
                            {
                                string subFolderName = Path.GetFileName(expanded.TrimEnd('\\', '/'));
                                string destSubDir = Path.Combine(targetDir, subFolderName);
                                long dirSize = CopyDirectorySmart(expanded, destSubDir, ref filesCopied, cfg);
                                itemBytes += dirSize;
                            }
                            catch (Exception ex)
                            {
                                Log(string.Format("Ошибка копирования папки {0}: {1}", expanded, ex.Message));
                            }
                        }
                    }

                    // 2.5. Внешние медиафайлы и список плагинов OBS Studio
                    BackupObsAssets(item, targetDir, cfg, ref filesCopied, ref itemBytes);

                    // 3. Экспорт реестра
                    if (item.registryKeys != null)
                    {
                        for (int rIdx = 0; rIdx < item.registryKeys.Count; rIdx++)
                        {
                            string rawKey = item.registryKeys[rIdx];
                            string normKey = NormalizeRegistryKey(rawKey);

                            if (IsRegistryExcluded(normKey, cfg))
                            {
                                Log(string.Format("[Исключение] Пропущен реестр: {0}", normKey));
                                continue;
                            }

                            string regFileName = string.Format("registry_{0}.reg", SanitizeFileName(normKey.Replace('\\', '_')));
                            string destRegFile = Path.Combine(targetDir, regFileName);

                            try
                            {
                                var psi = new ProcessStartInfo("reg.exe", string.Format("export \"{0}\" \"{1}\" /y", normKey, destRegFile));
                                psi.WindowStyle = ProcessWindowStyle.Hidden;
                                psi.CreateNoWindow = true;
                                using (var p = Process.Start(psi))
                                {
                                    p.WaitForExit(5000);
                                }

                                if (File.Exists(destRegFile))
                                {
                                    var rfi = new FileInfo(destRegFile);
                                    itemBytes += rfi.Length;
                                    filesCopied++;
                                    Log(string.Format("Экспорт реестра для {0}: {1} ({2:F2} KB)", item.name, normKey, rfi.Length / 1024.0));
                                }
                            }
                            catch (Exception rex)
                            {
                                Log(string.Format("Ошибка экспорта реестра {0}: {1}", normKey, rex.Message));
                            }
                        }
                    }

                    // 4. Генерация понятной инструкции «ИНСТРУКЦИЯ_КУДА_КИДАТЬ.txt» и «ВОССТАНОВИТЬ_ВРУЧНУЮ.bat»
                    GenerateManualRestoreFiles(item, targetDir);

                    // 5. Сверка целостности копии на диске
                    try
                    {
                        if (Directory.Exists(targetDir))
                        {
                            var verifiedFiles = Directory.GetFiles(targetDir, "*", SearchOption.AllDirectories)
                                .Where(f => !Path.GetFileName(f).StartsWith("ИНСТРУКЦИЯ", StringComparison.OrdinalIgnoreCase)
                                         && !Path.GetFileName(f).StartsWith("HOW_TO_RESTORE", StringComparison.OrdinalIgnoreCase)
                                         && !Path.GetFileName(f).StartsWith("ВОССТАНОВИТЬ", StringComparison.OrdinalIgnoreCase)
                                         && !Path.GetFileName(f).StartsWith("RESTORE_MANUALLY", StringComparison.OrdinalIgnoreCase))
                                .ToArray();
                            long verifiedBytes = 0;
                            foreach (var vf in verifiedFiles)
                            {
                                try { verifiedBytes += new FileInfo(vf).Length; }
                                catch (Exception vex) { Log("Предупреждение чтения размера " + vf + ": " + vex.Message); }
                            }
                            Log(string.Format("[Проверка целостности] {0}: файлов в бэкапе = {1}, размер на диске = {2:F2} KB", item.name, verifiedFiles.Length, verifiedBytes / 1024.0));
                        }
                    }
                    catch (Exception cex)
                    {
                        Log(string.Format("Ошибка проверки целостности {0}: {1}", item.name, cex.Message));
                    }

                    item.lastSize = itemBytes;
                    item.lastBackup = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                    overallBytes += itemBytes;
                    backedUpCount++;
                    Log(string.Format("Успешно: {0} ({1:F2} KB, обновлено файлов/реестров: {2})", item.name, itemBytes / 1024.0, filesCopied));
                }

                // 4.5. Удаление устаревших папок в Storage\Games и Storage\Apps, которых больше нет в конфиге
                var activeNamesBySection = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase)
                {
                    { "Games", new HashSet<string>(StringComparer.OrdinalIgnoreCase) },
                    { "Apps", new HashSet<string>(StringComparer.OrdinalIgnoreCase) }
                };
                var enabledNamesBySection = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase)
                {
                    { "Games", new HashSet<string>(StringComparer.OrdinalIgnoreCase) },
                    { "Apps", new HashSet<string>(StringComparer.OrdinalIgnoreCase) }
                };
                foreach (var cfgItem in cfg.items)
                {
                    string sec = cfgItem.type + "s";
                    string sn = SanitizeFileName(cfgItem.name);
                    if (!activeNamesBySection.ContainsKey(sec))
                        activeNamesBySection[sec] = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    activeNamesBySection[sec].Add(sn);

                    if (cfgItem.enabled)
                    {
                        if (!enabledNamesBySection.ContainsKey(sec))
                            enabledNamesBySection[sec] = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                        enabledNamesBySection[sec].Add(sn);
                    }
                }

                if (saveFolders)
                {
                    foreach (var sec in new[] { "Games", "Apps" })
                    {
                        string sectionDir = Path.Combine(storageRoot, sec);
                        if (!Directory.Exists(sectionDir)) continue;
                        try
                        {
                            foreach (var subDir in Directory.GetDirectories(sectionDir))
                            {
                                string dirName = Path.GetFileName(subDir);
                                if (!activeNamesBySection[sec].Contains(dirName))
                                {
                                    try
                                    {
                                        Directory.Delete(subDir, true);
                                        Log(string.Format("Удалена устаревшая папка бэкапа (элемент удалён из списка): {0}\\{1}", sec, dirName));
                                    }
                                    catch (Exception dex)
                                    {
                                        Log(string.Format("Не удалось удалить устаревшую папку {0}\\{1}: {2}", sec, dirName, dex.Message));
                                    }
                                }
                            }
                        }
                        catch (Exception sex)
                        {
                            Log(string.Format("Ошибка очистки устаревших папок в {0}: {1}", sec, sex.Message));
                        }
                    }
                }

                // 5. Создание полного или дифференциального ZIP-архива
                if (createZip)
                {
                    string todayZip = null;
                    string tempZip = null;
                    try
                    {
                        if (!Directory.Exists(archivesDir)) Directory.CreateDirectory(archivesDir);

                        try
                        {
                            foreach (var staleTmp in Directory.GetFiles(archivesDir, "Backup_*.zip.tmp"))
                            {
                                try
                                {
                                    File.Delete(staleTmp);
                                    Log("Удалён незавершённый временный архив: " + Path.GetFileName(staleTmp));
                                }
                                catch (Exception tex)
                                {
                                    Log(string.Format("Не удалось удалить временный архив {0}: {1}", Path.GetFileName(staleTmp), tex.Message));
                                }
                            }
                        }
                        catch (Exception scanEx)
                        {
                            Log("Ошибка сканирования незавершённых .zip.tmp архивов: " + scanEx.Message);
                        }

                        string baselinePath = Path.Combine(archivesDir, "_full_baseline.json");
                        ArchiveBaselineState baseline = null;
                        if (cfg.differentialLimit > 0 && File.Exists(baselinePath))
                        {
                            try
                            {
                                var jsBase = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
                                baseline = jsBase.Deserialize<ArchiveBaselineState>(File.ReadAllText(baselinePath, Encoding.UTF8));
                            }
                            catch (Exception bex)
                            {
                                Log("Не удалось прочитать _full_baseline.json (будет создан полный архив): " + bex.Message);
                                baseline = null;
                            }
                        }

                        bool isDifferential = cfg.differentialLimit > 0 &&
                            baseline != null &&
                            !string.IsNullOrEmpty(baseline.fullArchive) &&
                            File.Exists(Path.Combine(archivesDir, baseline.fullArchive)) &&
                            baseline.diffCount < cfg.differentialLimit &&
                            baseline.files != null;

                        string stamp = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss");
                        todayZip = Path.Combine(archivesDir, isDifferential
                            ? string.Format("Backup_Diff_{0}.zip", stamp)
                            : string.Format("Backup_{0}.zip", stamp));
                        tempZip = todayZip + ".tmp";

                        if (progress != null)
                        {
                            progress(isDifferential
                                ? (I18n.CurrentLanguage == "en" ? "Packing differential ZIP archive..." : "Упаковка дифференциального ZIP-архива...")
                                : (I18n.CurrentLanguage == "en" ? "Packing into ZIP archive..." : "Упаковка в ZIP-архив..."), 95);
                        }

                        if (File.Exists(tempZip))
                        {
                            try { File.Delete(tempZip); }
                            catch (Exception dex) { Log(string.Format("Не удалось удалить старый временный файл {0}: {1}", tempZip, dex.Message)); }
                        }

                        int entriesAdded = 0;
                        int entriesSkipped = 0;
                        var newFullFilesMap = isDifferential ? null : new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

                        using (var zipStream = new FileStream(tempZip, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20))
                        using (var zip = new ZipArchive(zipStream, ZipArchiveMode.Create))
                        {
                            if (isDifferential)
                            {
                                var metaEntry = zip.CreateEntry("_diff_meta.json", CompressionLevel.Fastest);
                                using (var sw = new StreamWriter(metaEntry.Open(), Encoding.UTF8))
                                {
                                    var metaObj = new Dictionary<string, object>();
                                    metaObj["baseFullArchive"] = baseline.fullArchive;
                                    metaObj["createdUtc"] = DateTime.UtcNow.ToString("o");
                                    sw.Write(new JavaScriptSerializer().Serialize(metaObj));
                                }
                            }

                            string[] sections = { "Games", "Apps" };
                            foreach (var section in sections)
                            {
                                string sectionSrc = Path.Combine(stageRoot, section);
                                if (!Directory.Exists(sectionSrc)) continue;

                                HashSet<string> allowedDirs = enabledNamesBySection.ContainsKey(section)
                                    ? enabledNamesBySection[section]
                                    : new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                                foreach (var itemDir in Directory.GetDirectories(sectionSrc))
                                {
                                    string itemDirName = Path.GetFileName(itemDir);
                                    if (!allowedDirs.Contains(itemDirName)) continue;

                                    foreach (var file in Directory.GetFiles(itemDir, "*", SearchOption.AllDirectories))
                                    {
                                        string entryName = (section + "/" + file.Substring(sectionSrc.Length)
                                            .TrimStart('\\', '/')).Replace('\\', '/');
                                        try
                                        {
                                            var fi = new FileInfo(file);
                                            string sig = fi.Length + ":" + fi.LastWriteTimeUtc.Ticks;

                                            if (isDifferential)
                                            {
                                                string prevSig;
                                                if (baseline.files.TryGetValue(entryName, out prevSig) && prevSig == sig)
                                                    continue;
                                            }
                                            else
                                            {
                                                newFullFilesMap[entryName] = sig;
                                            }

                                            zip.CreateEntryFromFile(file, entryName, CompressionLevel.Fastest);
                                            entriesAdded++;
                                        }
                                        catch (Exception fex)
                                        {
                                            entriesSkipped++;
                                            Log(string.Format("ZIP: пропущен файл ({0}): {1}", fex.Message, file));
                                        }
                                    }
                                }
                            }
                        }

                        if (isDifferential && entriesAdded == 0)
                        {
                            try { if (File.Exists(tempZip)) File.Delete(tempZip); }
                            catch (Exception dex) { Log("Не удалось удалить пустой diff-архив: " + dex.Message); }
                            tempZip = null;
                            Log("Дифференциальный бэкап: изменений с последнего полного архива не обнаружено, создание пустого архива пропущено.");
                        }
                        else
                        {
                            if (File.Exists(todayZip)) File.Delete(todayZip);
                            File.Move(tempZip, todayZip);
                            tempZip = null;

                            if (isDifferential)
                            {
                                baseline.diffCount++;
                                try
                                {
                                    var jsSave = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
                                    File.WriteAllText(baselinePath, jsSave.Serialize(baseline), Encoding.UTF8);
                                }
                                catch (Exception bex) { Log("Ошибка обновления _full_baseline.json: " + bex.Message); }
                                Log(string.Format("Создан дифференциальный ZIP-архив: {0} (база: {1}, файлов: {2}, пропущено: {3})", todayZip, baseline.fullArchive, entriesAdded, entriesSkipped));
                            }
                            else
                            {
                                if (cfg.differentialLimit > 0)
                                {
                                    var nextBaseline = new ArchiveBaselineState
                                    {
                                        fullArchive = Path.GetFileName(todayZip),
                                        diffCount = 0,
                                        files = newFullFilesMap
                                    };
                                    try
                                    {
                                        var jsSave = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
                                        File.WriteAllText(baselinePath, jsSave.Serialize(nextBaseline), Encoding.UTF8);
                                    }
                                    catch (Exception bex) { Log("Ошибка сохранения _full_baseline.json: " + bex.Message); }
                                }
                                Log(string.Format("Создан полный ZIP-архив: {0} (файлов: {1}, пропущено: {2})", todayZip, entriesAdded, entriesSkipped));
                            }

                            CleanOldArchives(archivesDir, cfg.maxZipArchivesToKeep);
                        }
                    }
                    catch (Exception ex)
                    {
                        Log("Ошибка создания ZIP архива: " + ex.Message);
                        if (tempZip != null)
                        {
                            try
                            {
                                if (File.Exists(tempZip)) File.Delete(tempZip);
                            }
                            catch (Exception dex)
                            {
                                Log("Не удалось удалить повреждённый временный архив " + tempZip + ": " + dex.Message);
                            }
                        }
                    }
                }

                // 6. Облачная синхронизация Rclone (если включена и настроена)
                if (cfg.syncCloudOnBackup && !string.IsNullOrWhiteSpace(cfg.rcloneRemote) && !cfg.rcloneRemote.Trim().StartsWith("("))
                {
                    if (progress != null) progress(I18n.CurrentLanguage == "en" ? "Syncing with cloud..." : "Синхронизация с облаком...", 98);
                    SyncCloud(cfg, msg => Log(msg));
                }

                cfg.lastBackupTime = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                SaveConfig(cfg);

                if (progress != null) progress(I18n.CurrentLanguage == "en" ? "Done! All backups updated." : "Готово! Все резервные копии обновлены.", 100);
                Log(string.Format("=== БЭКАП ЗАВЕРШЕН. Обработано: {0} элементов, общий размер: {1:F2} MB ===", backedUpCount, overallBytes / (1024.0 * 1024.0)));
            }
            finally
            {
                if (!saveFolders && Directory.Exists(stageRoot))
                {
                    try { Directory.Delete(stageRoot, true); }
                    catch (Exception stEx) { Log("Не удалось удалить временную папку упаковки ZIP: " + stEx.Message); }
                }
            }
        }

        private static void GenerateManualRestoreFiles(BackupItem item, string targetDir)
        {
            try
            {
                bool isEn = I18n.CurrentLanguage == "en";
                var docSb = new StringBuilder();
                docSb.AppendLine("================================================================================");
                docSb.AppendLine((isEn ? "  MANUAL RESTORE INSTRUCTIONS: " : "  ИНСТРУКЦИЯ ПО РУЧНОМУ ВОССТАНОВЛЕНИЮ: ") + item.name);
                docSb.AppendLine("================================================================================");
                docSb.AppendLine();
                docSb.AppendLine(isEn
                    ? "You can copy these files manually without ClearCore:"
                    : "Вы можете скопировать эти файлы руками без помощи программы ClearCore:");
                docSb.AppendLine();

                var batSb = new StringBuilder();
                batSb.AppendLine("@echo off");
                batSb.AppendLine("chcp 65001 >nul");
                batSb.AppendLine("echo ========================================================");
                batSb.AppendLine((isEn ? "echo  Manual restore: " : "echo  Ручное восстановление: ") + item.name);
                batSb.AppendLine("echo ========================================================");
                batSb.AppendLine("echo.");

                var associatedServices = GetAssociatedWindowsServices(item);
                foreach (var svc in associatedServices)
                {
                    batSb.AppendLine(string.Format(isEn ? "echo [Service] Stopping {0}..." : "echo [Служба] Остановка {0}...", svc));
                    batSb.AppendLine(string.Format("net stop \"{0}\" >nul 2>&1", svc));
                }

                int pIdx = 1;
                foreach (var rawPath in item.paths)
                {
                    string targetPath = ExpandPortablePath(rawPath);
                    bool isDir = targetPath.EndsWith("\\") || Directory.Exists(targetPath) || !Path.HasExtension(targetPath);
                    string folderOrFileName = Path.GetFileName(targetPath.TrimEnd('\\', '/'));

                    if (isDir)
                    {
                        docSb.AppendLine(string.Format(isEn ? "{0}. Copy folder \"{1}\" to:" : "{0}. Папку «{1}» скопируйте в:", pIdx++, folderOrFileName));
                        docSb.AppendLine("   " + targetPath);
                        docSb.AppendLine();

                        batSb.AppendLine(string.Format("if exist \"{0}\" (", folderOrFileName));
                        batSb.AppendLine(string.Format(isEn ? "    echo [Copy] Folder \"{0}\" -> \"{1}\"..." : "    echo [Копирование] Папка «{0}» -> «{1}»...", folderOrFileName, targetPath));
                        batSb.AppendLine(string.Format("    if not exist \"{0}\" mkdir \"{0}\"", targetPath));
                        batSb.AppendLine(string.Format("    xcopy \"{0}\" \"{1}\" /E /I /H /Y /Q >nul", folderOrFileName, targetPath));
                        batSb.AppendLine(")");
                    }
                    else
                    {
                        docSb.AppendLine(string.Format(isEn ? "{0}. Copy file \"{1}\" to:" : "{0}. Файл «{1}» скопируйте в:", pIdx++, folderOrFileName));
                        docSb.AppendLine("   " + targetPath);
                        docSb.AppendLine();

                        string parentDir = Path.GetDirectoryName(targetPath);
                        batSb.AppendLine(string.Format("if exist \"{0}\" (", folderOrFileName));
                        batSb.AppendLine(string.Format(isEn ? "    echo [Copy] File \"{0}\" -> \"{1}\"..." : "    echo [Копирование] Файл «{0}» -> «{1}»...", folderOrFileName, targetPath));
                        batSb.AppendLine(string.Format("    if not exist \"{0}\" mkdir \"{0}\"", parentDir));
                        batSb.AppendLine(string.Format("    copy /Y \"{0}\" \"{1}\" >nul", folderOrFileName, targetPath));
                        batSb.AppendLine(")");
                    }
                }

                if (item.registryKeys != null && item.registryKeys.Count > 0)
                {
                    docSb.AppendLine(string.Format(isEn ? "{0}. Windows Registry settings (*.reg):" : "{0}. Настройки реестра Windows (*.reg):", pIdx++));
                    docSb.AppendLine(isEn
                        ? "   Double-click the .reg file in this folder and click Yes to restore it into the registry."
                        : "   Дважды кликните по файлу .reg в этой папке и нажмите «Да» для восстановления в реестр.");
                    docSb.AppendLine();

                    batSb.AppendLine("for %%f in (*.reg) do (");
                    batSb.AppendLine(isEn ? "    echo [Registry] Importing %%f..." : "    echo [Реестр] Импорт %%f...");
                    batSb.AppendLine("    reg.exe import \"%%f\" >nul");
                    batSb.AppendLine(")");
                }

                string obsMapFile = Path.Combine(targetDir, "_obs_assets_map.json");
                if (File.Exists(obsMapFile))
                {
                    try
                    {
                        var js = new JavaScriptSerializer();
                        js.MaxJsonLength = int.MaxValue;
                        var mapData = js.Deserialize<Dictionary<string, object>>(File.ReadAllText(obsMapFile, Encoding.UTF8));
                        if (mapData != null && mapData.ContainsKey("assets") && mapData["assets"] is System.Collections.IEnumerable)
                        {
                            var assetList = new List<IDictionary<string, object>>();
                            foreach (var obj in (System.Collections.IEnumerable)mapData["assets"])
                            {
                                var d = obj as IDictionary<string, object>;
                                if (d != null) assetList.Add(d);
                            }

                            if (assetList.Count > 0)
                            {
                                docSb.AppendLine(string.Format(isEn ? "{0}. External OBS Studio media assets (_obs_assets):" : "{0}. Внешние медиафайлы сцен OBS Studio (_obs_assets):", pIdx++));
                                foreach (var entry in assetList)
                                {
                                    string orig = entry.ContainsKey("originalPath") && entry["originalPath"] != null ? entry["originalPath"].ToString() : "";
                                    string rel = entry.ContainsKey("relBackupPath") && entry["relBackupPath"] != null ? entry["relBackupPath"].ToString() : "";
                                    bool isDirEntry = entry.ContainsKey("isDir") && entry["isDir"] is bool && (bool)entry["isDir"];
                                    if (string.IsNullOrEmpty(orig) || string.IsNullOrEmpty(rel)) continue;

                                    string relWithRoot = Path.Combine("_obs_assets", rel);
                                    docSb.AppendLine(string.Format("   {0} -> {1}", relWithRoot, orig));

                                    if (isDirEntry)
                                    {
                                        batSb.AppendLine(string.Format("if exist \"{0}\" (", relWithRoot));
                                        batSb.AppendLine(string.Format(isEn ? "    echo [OBS Asset] Folder \"{0}\" -> \"{1}\"..." : "    echo [OBS Медиа] Папка «{0}» -> «{1}»...", relWithRoot, orig));
                                        batSb.AppendLine(string.Format("    if not exist \"{0}\" mkdir \"{0}\"", orig));
                                        batSb.AppendLine(string.Format("    xcopy \"{0}\" \"{1}\" /E /I /H /Y /Q >nul", relWithRoot, orig));
                                        batSb.AppendLine(")");
                                    }
                                    else
                                    {
                                        string parentDir = Path.GetDirectoryName(orig);
                                        batSb.AppendLine(string.Format("if exist \"{0}\" (", relWithRoot));
                                        batSb.AppendLine(string.Format(isEn ? "    echo [OBS Asset] File \"{0}\" -> \"{1}\"..." : "    echo [OBS Медиа] Файл «{0}» -> «{1}»...", relWithRoot, orig));
                                        if (!string.IsNullOrEmpty(parentDir))
                                            batSb.AppendLine(string.Format("    if not exist \"{0}\" mkdir \"{0}\"", parentDir));
                                        batSb.AppendLine(string.Format("    copy /Y \"{0}\" \"{1}\" >nul", relWithRoot, orig));
                                        batSb.AppendLine(")");
                                    }
                                }
                                docSb.AppendLine();
                            }
                        }
                    }
                    catch { }
                }

                if (File.Exists(Path.Combine(targetDir, "OBS_PLUGINS.txt")))
                {
                    docSb.AppendLine(string.Format(isEn
                        ? "{0}. Third-party OBS plugins: see OBS_PLUGINS.txt in this folder and reinstall them on the new Windows system."
                        : "{0}. Сторонние плагины OBS: откройте файл OBS_PLUGINS.txt в этой папке и переустановите их на новой Windows.", pIdx++));
                    docSb.AppendLine();
                }

                docSb.AppendLine("--------------------------------------------------------------------------------");
                if (isEn)
                {
                    docSb.AppendLine("TIP: You can also simply run \"RESTORE_MANUALLY.bat\" in this folder,");
                    docSb.AppendLine("and it will automatically place all folders, files, and registry keys back!");
                }
                else
                {
                    docSb.AppendLine("СОВЕТ: Вы также можете просто запустить файл «ВОССТАНОВИТЬ_ВРУЧНУЮ.bat»");
                    docSb.AppendLine("в этой папке, и он автоматически разложит все папки и реестр по местам!");
                }

                batSb.AppendLine("echo.");
                foreach (var svc in associatedServices)
                {
                    batSb.AppendLine(string.Format(isEn ? "echo [Service] Starting {0}..." : "echo [Служба] Запуск {0}...", svc));
                    batSb.AppendLine(string.Format("net start \"{0}\" >nul 2>&1", svc));
                }
                batSb.AppendLine(isEn
                    ? "echo [SUCCESS] All folders, files, and registry settings were successfully restored!"
                    : "echo [УСПЕХ] Все папки, файлы и настройки реестра успешно восстановлены!");
                batSb.AppendLine("echo.");
                batSb.AppendLine("pause");

                if (isEn)
                {
                    File.WriteAllText(Path.Combine(targetDir, "HOW_TO_RESTORE.txt"), docSb.ToString(), Encoding.UTF8);
                    File.WriteAllText(Path.Combine(targetDir, "RESTORE_MANUALLY.bat"), batSb.ToString(), new UTF8Encoding(false));
                }
                else
                {
                    File.WriteAllText(Path.Combine(targetDir, "ИНСТРУКЦИЯ_КУДА_КИДАТЬ.txt"), docSb.ToString(), Encoding.UTF8);
                    File.WriteAllText(Path.Combine(targetDir, "ВОССТАНОВИТЬ_ВРУЧНУЮ.bat"), batSb.ToString(), Encoding.GetEncoding(866)); // CP866 for Windows CMD
                }
            }
            catch (Exception ex)
            {
                Log("Ошибка генерации файлов ручного восстановления: " + ex.Message);
            }
        }

        private static bool ExtractEntriesFromZip(string zipPath, string entryPrefix, string destDir)
        {
            bool extractedAny = false;
            string destFull = Path.GetFullPath(destDir).TrimEnd('\\') + Path.DirectorySeparatorChar;
            using (var za = ZipFile.OpenRead(zipPath))
            {
                foreach (var entry in za.Entries)
                {
                    if (string.IsNullOrEmpty(entry.Name)) continue;
                    if (!entry.FullName.StartsWith(entryPrefix, StringComparison.OrdinalIgnoreCase)) continue;

                    string rel = entry.FullName.Substring(entryPrefix.Length).Replace('/', '\\').TrimStart('\\');
                    if (string.IsNullOrEmpty(rel)) continue;

                    string outPath = Path.GetFullPath(Path.Combine(destDir, rel));
                    if (!outPath.StartsWith(destFull, StringComparison.OrdinalIgnoreCase)) continue;

                    string parent = Path.GetDirectoryName(outPath);
                    if (!string.IsNullOrEmpty(parent) && !Directory.Exists(parent))
                        Directory.CreateDirectory(parent);

                    using (var es = entry.Open())
                    using (var fs = new FileStream(outPath, FileMode.Create, FileAccess.Write, FileShare.None))
                    {
                        es.CopyTo(fs);
                    }
                    try { File.SetLastWriteTimeUtc(outPath, entry.LastWriteTime.UtcDateTime); }
                    catch (Exception tex) { Log("Предупреждение установки времени из ZIP (" + outPath + "): " + tex.Message); }
                    extractedAny = true;
                }
            }
            return extractedAny;
        }

        private static bool ExtractItemFromArchives(string archivesDir, string section, string safeName, string tempExtractDir)
        {
            if (string.IsNullOrEmpty(archivesDir) || !Directory.Exists(archivesDir)) return false;
            try
            {
                string prefix = (section + "/" + safeName + "/").Replace('\\', '/');
                var fullZips = Directory.GetFiles(archivesDir, "Backup_2*.zip")
                    .Select(f => new FileInfo(f))
                    .OrderByDescending(f => f.LastWriteTimeUtc)
                    .ToList();

                FileInfo matchedFull = null;
                foreach (var fz in fullZips)
                {
                    try
                    {
                        using (var za = ZipFile.OpenRead(fz.FullName))
                        {
                            if (za.Entries.Any(e => !string.IsNullOrEmpty(e.Name) && e.FullName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
                            {
                                matchedFull = fz;
                                break;
                            }
                        }
                    }
                    catch (Exception zex)
                    {
                        Log("Ошибка чтения полного архива " + fz.Name + ": " + zex.Message);
                    }
                }

                if (matchedFull == null) return false;
                if (!Directory.Exists(tempExtractDir)) Directory.CreateDirectory(tempExtractDir);

                bool ok = ExtractEntriesFromZip(matchedFull.FullName, prefix, tempExtractDir);
                Log(string.Format("Извлечена полная копия «{0}» из {1}", safeName, matchedFull.Name));

                var diffZips = Directory.GetFiles(archivesDir, "Backup_Diff_*.zip")
                    .Select(f => new FileInfo(f))
                    .Where(f => f.LastWriteTimeUtc >= matchedFull.LastWriteTimeUtc)
                    .OrderBy(f => f.LastWriteTimeUtc)
                    .ToList();

                foreach (var dz in diffZips)
                {
                    try
                    {
                        bool belongsToFull = true;
                        using (var za = ZipFile.OpenRead(dz.FullName))
                        {
                            var metaEntry = za.GetEntry("_diff_meta.json");
                            if (metaEntry != null)
                            {
                                using (var sr = new StreamReader(metaEntry.Open(), Encoding.UTF8))
                                {
                                    var meta = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(sr.ReadToEnd());
                                    if (meta != null && meta.ContainsKey("baseFullArchive") && meta["baseFullArchive"] != null)
                                    {
                                        string baseName = meta["baseFullArchive"].ToString();
                                        belongsToFull = string.Equals(baseName, matchedFull.Name, StringComparison.OrdinalIgnoreCase);
                                    }
                                }
                            }
                        }
                        if (belongsToFull && ExtractEntriesFromZip(dz.FullName, prefix, tempExtractDir))
                        {
                            Log(string.Format("Наложена дифференциальная копия «{0}» из {1}", safeName, dz.Name));
                        }
                    }
                    catch (Exception dex)
                    {
                        Log("Ошибка применения diff-архива " + dz.Name + ": " + dex.Message);
                    }
                }
                return ok;
            }
            catch (Exception ex)
            {
                Log("Ошибка извлечения из архивов для " + safeName + ": " + ex.Message);
                return false;
            }
        }

        public static void PerformRestore(AppConfig cfg, List<string> itemIds, Action<string, int> progress = null)
        {
            Log("=== ЗАПУСК ВОССТАНОВЛЕНИЯ ===");
            string storageRoot = GetStorageRoot(cfg);
            string archivesDir = Path.Combine(storageRoot, "Archives");

            int total = itemIds.Count > 0 ? itemIds.Count : 1;
            int current = 0;

            foreach (var id in itemIds)
            {
                current++;
                var item = cfg.items.FirstOrDefault(x => x.id == id);
                if (item == null) continue;

                if (progress != null) progress(string.Format(I18n.CurrentLanguage == "en" ? "Restoring: {0}..." : "Восстановление: {0}...", item.name), (current * 100) / total);

                var servicesToRestart = new List<string>();
                foreach (var svc in GetAssociatedWindowsServices(item))
                {
                    if (IsWindowsServiceRunning(svc) && ControlWindowsService(svc, false))
                    {
                        servicesToRestart.Add(svc);
                    }
                }

                string safeName = SanitizeFileName(item.name);
                string backupDir = Path.Combine(storageRoot, item.type + "s", safeName);
                string tempZipExtractDir = null;

                if (!Directory.Exists(backupDir))
                {
                    tempZipExtractDir = Path.Combine(Path.GetTempPath(), "ClearCore_Restore_" + Guid.NewGuid().ToString("N"));
                    if (progress != null) progress(I18n.T("RestoreFromZipNotice"), (current * 100) / total);
                    if (ExtractItemFromArchives(archivesDir, item.type + "s", safeName, tempZipExtractDir))
                    {
                        backupDir = tempZipExtractDir;
                    }
                    else
                    {
                        try { if (Directory.Exists(tempZipExtractDir)) Directory.Delete(tempZipExtractDir, true); }
                        catch (Exception tex) { Log("Ошибка очистки временной папки восстановления: " + tex.Message); }
                        foreach (var svc in servicesToRestart) ControlWindowsService(svc, true);
                        Log(string.Format("Копия для {0} не найдена ни в папке, ни в ZIP-архивах.", item.name));
                        continue;
                    }
                }

                try
                {
                    // 1. Восстановление файлов с адаптацией дисков и профилей
                    foreach (var rawPath in item.paths)
                    {
                        bool shouldSkip;
                        string targetPath = ResolveRestoreTargetPath(rawPath, cfg, item.name, out shouldSkip);
                        if (shouldSkip) continue;

                        string itemName = Path.GetFileName(targetPath.TrimEnd('\\', '/'));
                        string candidateDir = !string.IsNullOrEmpty(itemName) ? Path.Combine(backupDir, itemName) : "";
                        string candidateFile = !string.IsNullOrEmpty(itemName) ? Path.Combine(backupDir, itemName) : "";

                        bool isDirBackup = (!string.IsNullOrEmpty(candidateDir) && Directory.Exists(candidateDir))
                            || targetPath.EndsWith("\\")
                            || Directory.Exists(targetPath)
                            || (!File.Exists(candidateFile) && !Path.HasExtension(targetPath));

                        if (isDirBackup && (string.IsNullOrEmpty(candidateFile) || !File.Exists(candidateFile)))
                        {
                            string srcDir = (!string.IsNullOrEmpty(candidateDir) && Directory.Exists(candidateDir)) ? candidateDir : backupDir;

                            if (Directory.Exists(srcDir))
                            {
                                if (!Directory.Exists(targetPath)) Directory.CreateDirectory(targetPath);
                                int dummy = 0;
                                CopyDirectorySmart(srcDir, targetPath, ref dummy);
                                Log(string.Format("Восстановлена папка: {0} -> {1}", srcDir, targetPath));
                            }
                        }
                        else
                        {
                            string fileName = Path.GetFileName(targetPath);
                            string srcFile = Path.Combine(backupDir, fileName);
                            if (!File.Exists(srcFile) && Directory.Exists(backupDir))
                            {
                                srcFile = Directory.GetFiles(backupDir, fileName, SearchOption.AllDirectories).FirstOrDefault();
                            }

                            if (!string.IsNullOrEmpty(srcFile) && File.Exists(srcFile))
                            {
                                string parentDir = Path.GetDirectoryName(targetPath);
                                if (!Directory.Exists(parentDir)) Directory.CreateDirectory(parentDir);
                                File.Copy(srcFile, targetPath, true);
                                Log(string.Format("Восстановлен файл: {0} -> {1}", srcFile, targetPath));
                            }
                        }
                    }

                    // 1.5. Восстановление внешних медиафайлов и адаптация путей профиля для OBS Studio
                    RestoreObsAssets(item, backupDir, cfg);

                    // 2. Восстановление реестра из .reg файлов
                    try
                    {
                        var regFiles = Directory.GetFiles(backupDir, "*.reg");
                        foreach (var rf in regFiles)
                        {
                            var psi = new ProcessStartInfo("reg.exe", string.Format("import \"{0}\"", rf));
                            psi.WindowStyle = ProcessWindowStyle.Hidden;
                            psi.CreateNoWindow = true;
                            using (var p = Process.Start(psi))
                            {
                                p.WaitForExit(5000);
                            }
                            Log(string.Format("Импортирован файл реестра: {0}", Path.GetFileName(rf)));
                        }
                    }
                    catch (Exception rex)
                    {
                        Log(string.Format("Ошибка импорта реестра для {0}: {1}", item.name, rex.Message));
                    }

                    // 3. Автодокачка модов из .index\*.pw.toml (если ранее был включён лёгкий режим модов)
                    RestorePwTomlMods(item, cfg);
                }
                finally
                {
                    if (!string.IsNullOrEmpty(tempZipExtractDir) && Directory.Exists(tempZipExtractDir))
                    {
                        try { Directory.Delete(tempZipExtractDir, true); }
                        catch (Exception tex) { Log("Не удалось удалить временную папку распаковки: " + tex.Message); }
                    }
                    foreach (var svc in servicesToRestart)
                    {
                        ControlWindowsService(svc, true);
                    }
                }
            }

            if (progress != null) progress(I18n.CurrentLanguage == "en" ? "Restore completed successfully!" : "Восстановление успешно завершено!", 100);
            Log("=== ВОССТАНОВЛЕНИЕ ЗАВЕРШЕНО ===");
        }

        private static void CleanOldArchives(string archivesDir, int keepCount)
        {
            try
            {
                int safeKeep = Math.Max(1, keepCount);
                var fullZips = Directory.GetFiles(archivesDir, "Backup_2*.zip")
                    .Select(f => new FileInfo(f))
                    .OrderByDescending(f => f.LastWriteTimeUtc)
                    .ToList();

                DateTime oldestRemainingFullUtc = DateTime.MinValue;
                if (fullZips.Count > safeKeep)
                {
                    for (int i = safeKeep; i < fullZips.Count; i++)
                    {
                        try
                        {
                            fullZips[i].Delete();
                            Log("Удален старый полный архив: " + fullZips[i].Name);
                        }
                        catch (Exception ex)
                        {
                            Log("Ошибка удаления старого архива " + fullZips[i].Name + ": " + ex.Message);
                        }
                    }
                    oldestRemainingFullUtc = fullZips[safeKeep - 1].LastWriteTimeUtc;
                }
                else if (fullZips.Count > 0)
                {
                    oldestRemainingFullUtc = fullZips[fullZips.Count - 1].LastWriteTimeUtc;
                }

                if (oldestRemainingFullUtc > DateTime.MinValue)
                {
                    var diffZips = Directory.GetFiles(archivesDir, "Backup_Diff_*.zip")
                        .Select(f => new FileInfo(f))
                        .ToList();
                    foreach (var dz in diffZips)
                    {
                        if (dz.LastWriteTimeUtc < oldestRemainingFullUtc)
                        {
                            try
                            {
                                dz.Delete();
                                Log("Удален устаревший дифференциальный архив: " + dz.Name);
                            }
                            catch (Exception ex)
                            {
                                Log("Ошибка удаления diff-архива " + dz.Name + ": " + ex.Message);
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Log("Ошибка очистки старых архивов: " + ex.Message);
            }
        }

        public static bool HasItemChangedSince(BackupItem item, AppConfig cfg, DateTime sinceLocal)
        {
            if (item == null || item.paths == null || item.paths.Count == 0) return false;
            try
            {
                foreach (var rawPath in item.paths)
                {
                    string expanded = ApplyRedirects(ExpandPortablePath(rawPath), cfg, false);
                    if (string.IsNullOrEmpty(expanded)) continue;
                    if (File.Exists(expanded))
                    {
                        if (!IsPathExcluded(expanded, cfg) && File.GetLastWriteTime(expanded) > sinceLocal)
                            return true;
                    }
                    else if (Directory.Exists(expanded))
                    {
                        foreach (var fi in SafeEnumerateFiles(new DirectoryInfo(expanded)))
                        {
                            if (!IsPathExcluded(fi.FullName, cfg) && fi.LastWriteTime > sinceLocal)
                                return true;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Log("Ошибка проверки изменений элемента " + item.name + ": " + ex.Message);
                return true;
            }
            return false;
        }

        private static bool CopyFileWithRetry(string sourcePath, string destPath, int maxRetries = 3)
        {
            if (string.IsNullOrEmpty(sourcePath) || string.IsNullOrEmpty(destPath)) return false;
            try
            {
                var srcInfo = new FileInfo(sourcePath);
                if (!srcInfo.Exists) return false;

                // Защита целостности: не перезаписываем существующую ненулевую копию пустым (0-байтным) файлом
                if (srcInfo.Length == 0 && File.Exists(destPath))
                {
                    var dstInfo = new FileInfo(destPath);
                    if (dstInfo.Length > 0)
                    {
                        Log(string.Format("[Защита целостности] Пропуск перезаписи «{0}»: исходный файл пуст (0 байт), сохранён рабочий бэкап ({1} байт).", srcInfo.Name, dstInfo.Length));
                        return false;
                    }
                }
            }
            catch { }

            for (int attempt = 1; attempt <= maxRetries; attempt++)
            {
                try
                {
                    string dstDir = Path.GetDirectoryName(destPath);
                    if (!string.IsNullOrEmpty(dstDir) && !Directory.Exists(dstDir))
                        Directory.CreateDirectory(dstDir);

                    using (var src = new FileStream(sourcePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    using (var dst = new FileStream(destPath, FileMode.Create, FileAccess.Write, FileShare.Read))
                    {
                        src.CopyTo(dst);
                    }
                    try { File.SetLastWriteTimeUtc(destPath, File.GetLastWriteTimeUtc(sourcePath)); } catch { }
                    return true;
                }
                catch (IOException)
                {
                    if (attempt < maxRetries) System.Threading.Thread.Sleep(120 * attempt);
                }
                catch
                {
                    break;
                }
            }

            try
            {
                File.Copy(sourcePath, destPath, true);
                return true;
            }
            catch (Exception ex)
            {
                Log(string.Format("Ошибка копирования файла {0}: {1}", sourcePath, ex.Message));
                return false;
            }
        }

        private static List<string> GetAssociatedWindowsServices(BackupItem item)
        {
            var services = new List<string>();
            if (item == null) return services;
            bool isWindhawk = (!string.IsNullOrEmpty(item.name) && item.name.IndexOf("windhawk", StringComparison.OrdinalIgnoreCase) >= 0)
                || (item.paths != null && item.paths.Any(p => p.IndexOf("windhawk", StringComparison.OrdinalIgnoreCase) >= 0))
                || (item.registryKeys != null && item.registryKeys.Any(r => r.IndexOf("windhawk", StringComparison.OrdinalIgnoreCase) >= 0));
            if (isWindhawk) services.Add("WindhawkService");
            return services;
        }

        private static bool IsWindowsServiceRunning(string serviceName)
        {
            if (string.IsNullOrEmpty(serviceName)) return false;
            try
            {
                var psi = new ProcessStartInfo("sc.exe", "query \"" + serviceName + "\"")
                {
                    RedirectStandardOutput = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                using (var p = Process.Start(psi))
                {
                    string outStr = p.StandardOutput.ReadToEnd();
                    p.WaitForExit(4000);
                    return outStr.IndexOf("RUNNING", StringComparison.OrdinalIgnoreCase) >= 0;
                }
            }
            catch { return false; }
        }

        private static bool ControlWindowsService(string serviceName, bool start)
        {
            if (string.IsNullOrEmpty(serviceName)) return false;
            try
            {
                string verb = start ? "start" : "stop";
                var psi = new ProcessStartInfo("sc.exe", verb + " \"" + serviceName + "\"")
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WindowStyle = ProcessWindowStyle.Hidden
                };
                using (var p = Process.Start(psi))
                {
                    p.WaitForExit(10000);
                    if (!start)
                    {
                        for (int i = 0; i < 16; i++)
                        {
                            if (!IsWindowsServiceRunning(serviceName)) break;
                            System.Threading.Thread.Sleep(400);
                        }
                    }
                    Log(string.Format("[Служба] {0} {1}: ExitCode={2}", start ? "Запуск" : "Остановка", serviceName, p.ExitCode));
                    return p.ExitCode == 0 || !IsWindowsServiceRunning(serviceName);
                }
            }
            catch (Exception ex)
            {
                Log(string.Format("[Служба] Ошибка управления {0}: {1}", serviceName, ex.Message));
                return false;
            }
        }

        private static void ParsePwTomlEntry(string tomlPath, out string filename, out string url, out string hashFormat, out string hashValue)
        {
            filename = ""; url = ""; hashFormat = ""; hashValue = "";
            try
            {
                foreach (var raw in File.ReadAllLines(tomlPath, Encoding.UTF8))
                {
                    string line = raw.Trim();
                    if (string.IsNullOrEmpty(line) || line.StartsWith("#") || line.StartsWith("[")) continue;
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string k = line.Substring(0, eq).Trim().ToLowerInvariant();
                    string v = line.Substring(eq + 1).Trim().Trim('"', '\'');
                    if (k == "filename" && string.IsNullOrEmpty(filename)) filename = v;
                    else if (k == "url" && string.IsNullOrEmpty(url)) url = v;
                    else if (k == "hash-format" && string.IsNullOrEmpty(hashFormat)) hashFormat = v.ToLowerInvariant();
                    else if (k == "hash" && string.IsNullOrEmpty(hashValue)) hashValue = v.ToLowerInvariant();
                }
            }
            catch { }
        }

        private static HashSet<string> GetPwTomlDownloadableFilenames(string dirPath)
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                string indexDir = Path.Combine(dirPath, ".index");
                if (!Directory.Exists(indexDir)) return set;
                foreach (var tf in Directory.GetFiles(indexDir, "*.pw.toml"))
                {
                    string fn, url, hf, hv;
                    ParsePwTomlEntry(tf, out fn, out url, out hf, out hv);
                    if (!string.IsNullOrEmpty(fn) && !string.IsNullOrEmpty(url) &&
                        (url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || url.StartsWith("https://", StringComparison.OrdinalIgnoreCase)))
                    {
                        set.Add(fn);
                    }
                }
            }
            catch { }
            return set;
        }

        private static void RestorePwTomlMods(BackupItem item, AppConfig cfg)
        {
            if (item == null || item.paths == null) return;
            try
            {
                System.Net.ServicePointManager.SecurityProtocol |= (System.Net.SecurityProtocolType)3072 | (System.Net.SecurityProtocolType)12288;
            }
            catch { }

            foreach (var rawPath in item.paths)
            {
                bool shouldSkip;
                string targetRoot = ResolveRestoreTargetPath(rawPath, cfg, item.name, out shouldSkip);
                if (shouldSkip || string.IsNullOrEmpty(targetRoot) || !Directory.Exists(targetRoot)) continue;

                try
                {
                    foreach (var indexDir in Directory.GetDirectories(targetRoot, ".index", SearchOption.AllDirectories))
                    {
                        string modsDir = Path.GetDirectoryName(indexDir);
                        if (string.IsNullOrEmpty(modsDir)) continue;
                        foreach (var tomlFile in Directory.GetFiles(indexDir, "*.pw.toml"))
                        {
                            string fn, url, hf, hv;
                            ParsePwTomlEntry(tomlFile, out fn, out url, out hf, out hv);
                            if (string.IsNullOrEmpty(fn) || string.IsNullOrEmpty(url)) continue;
                            if (!url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) && !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) continue;

                            string destModPath = Path.Combine(modsDir, fn);
                            if (File.Exists(destModPath)) continue;

                            string tmpDownload = destModPath + ".tmp";
                            try
                            {
                                using (var wc = new TimeoutWebClient(20000))
                                {
                                    wc.Headers[System.Net.HttpRequestHeader.UserAgent] = "ClearCore/2.0";
                                    wc.DownloadFile(url, tmpDownload);
                                }

                                bool hashOk = true;
                                if (!string.IsNullOrEmpty(hv) && (hf == "sha256" || hf == "sha1" || hf == "sha512"))
                                {
                                    using (System.Security.Cryptography.HashAlgorithm hasher =
                                        hf == "sha1" ? (System.Security.Cryptography.HashAlgorithm)System.Security.Cryptography.SHA1.Create() :
                                        hf == "sha512" ? (System.Security.Cryptography.HashAlgorithm)System.Security.Cryptography.SHA512.Create() :
                                        System.Security.Cryptography.SHA256.Create())
                                    using (var fs = File.OpenRead(tmpDownload))
                                    {
                                        byte[] hbytes = hasher.ComputeHash(fs);
                                        string hex = BitConverter.ToString(hbytes).Replace("-", "").ToLowerInvariant();
                                        hashOk = hex == hv;
                                    }
                                }

                                if (hashOk)
                                {
                                    if (File.Exists(destModPath)) File.Delete(destModPath);
                                    File.Move(tmpDownload, destModPath);
                                    Log(string.Format("[pw.toml] Докачан мод: {0}", fn));
                                }
                                else
                                {
                                    Log(string.Format("[pw.toml] Несовпадение хэша при загрузке {0}", fn));
                                }
                            }
                            catch (Exception dlEx)
                            {
                                Log(string.Format("[pw.toml] Ошибка загрузки {0}: {1}", fn, dlEx.Message));
                            }
                            finally
                            {
                                try { if (File.Exists(tmpDownload)) File.Delete(tmpDownload); }
                                catch (Exception dex) { Log("[pw.toml] Не удалось удалить временный файл " + tmpDownload + ": " + dex.Message); }
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    Log(string.Format("[pw.toml] Ошибка обхода модов в {0}: {1}", targetRoot, ex.Message));
                }
            }
        }

        private static bool IsJunkRelativePath(string fullPath)
        {
            if (string.IsNullOrEmpty(fullPath)) return false;
            string norm = fullPath.Replace('/', '\\').ToLowerInvariant();
            return norm.EndsWith("\\local storage\\leveldb") || norm.Contains("\\local storage\\leveldb\\");
        }

        public static long CopyDirectorySmart(string sourceDir, string destinationDir, ref int fileCount, AppConfig cfg = null)
        {
            long bytes = 0;
            var dir = new DirectoryInfo(sourceDir);
            if (!dir.Exists) return 0;
            if (IsJunkSubfolder(dir.Name) || IsJunkRelativePath(dir.FullName)) return 0;
            if (cfg != null && IsPathExcluded(dir.FullName, cfg)) return 0;

            if (!Directory.Exists(destinationDir)) Directory.CreateDirectory(destinationDir);

            FileInfo[] files = null;
            try { files = dir.GetFiles(); } catch { }

            string normDirLower = dir.FullName.Replace('/', '\\').ToLowerInvariant();
            bool isModsOrPluginsDir = normDirLower.EndsWith("\\mods") || normDirLower.Contains("\\mods\\") ||
                                      normDirLower.EndsWith("\\modssource") || normDirLower.Contains("\\modssource\\") ||
                                      normDirLower.EndsWith("\\plugins") || normDirLower.Contains("\\plugins\\");

            HashSet<string> skipTomlMods = (cfg != null && cfg.lightModsMode)
                ? GetPwTomlDownloadableFilenames(dir.FullName)
                : null;

            if (files != null)
            {
                foreach (var file in files)
                {
                    if (cfg != null && IsPathExcluded(file.FullName, cfg)) continue;

                    string fnLower = file.Name.ToLowerInvariant();
                    string ext = file.Extension.ToLowerInvariant();

                    // Исключаем только дистрибутивы/дампы/логи и бинарники движка (кроме .dll в папках модов/плагинов)
                    bool isInstallerExe = ext == ".exe" && (fnLower.StartsWith("installer") || fnLower.Contains("setup") || fnLower == "update.exe" || fnLower == "updater.exe");
                    if (isInstallerExe || ext == ".msi" || ext == ".msix" || ext == ".appx" || ext == ".nupkg" ||
                        ext == ".dmp" || ext == ".mdmp" || ext == ".hdmp" || ext == ".pdb" ||
                        (ext == ".dll" && !isModsOrPluginsDir) ||
                        (ext == ".exe" && !isModsOrPluginsDir && fnLower != "windhawk.exe"))
                    {
                        continue;
                    }

                    if (skipTomlMods != null && skipTomlMods.Count > 0 && (ext == ".jar" || ext == ".zip") && skipTomlMods.Contains(file.Name))
                    {
                        Log(string.Format("[Лёгкий режим модов] Пропуск (доступен в .pw.toml): {0}", file.Name));
                        continue;
                    }

                    string targetFilePath = Path.Combine(destinationDir, file.Name);
                    bool needCopy = true;
                    if (File.Exists(targetFilePath))
                    {
                        var destFi = new FileInfo(targetFilePath);
                        if (destFi.Length == file.Length && destFi.LastWriteTimeUtc >= file.LastWriteTimeUtc)
                        {
                            needCopy = false;
                        }
                    }

                    if (needCopy)
                    {
                        if (CopyFileWithRetry(file.FullName, targetFilePath))
                        {
                            fileCount++;
                        }
                    }
                    bytes += file.Length;
                }
            }

            DirectoryInfo[] subDirs = null;
            try { subDirs = dir.GetDirectories(); } catch { }

            if (subDirs != null)
            {
                foreach (var subDir in subDirs)
                {
                    if (cfg != null && IsPathExcluded(subDir.FullName, cfg)) continue;

                    string newDestinationDir = Path.Combine(destinationDir, subDir.Name);
                    bytes += CopyDirectorySmart(subDir.FullName, newDestinationDir, ref fileCount, cfg);
                }
            }

            return bytes;
        }

        public static void CopyDirectorySimple(string sourceDir, string destinationDir)
        {
            var dir = new DirectoryInfo(sourceDir);
            if (!dir.Exists) return;

            if (!Directory.Exists(destinationDir)) Directory.CreateDirectory(destinationDir);

            foreach (var file in dir.GetFiles())
            {
                file.CopyTo(Path.Combine(destinationDir, file.Name), true);
            }

            foreach (var subDir in dir.GetDirectories())
            {
                CopyDirectorySimple(subDir.FullName, Path.Combine(destinationDir, subDir.Name));
            }
        }

        public static void ResolveShortcutInfo(string shortcutFilename, out string targetPath, out string arguments)
        {
            targetPath = shortcutFilename;
            arguments = "";
            if (string.IsNullOrEmpty(shortcutFilename) || !shortcutFilename.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
                return;

            try
            {
                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                if (shellType != null)
                {
                    object shell = Activator.CreateInstance(shellType);
                    object shortcut = shellType.InvokeMember("CreateShortcut", System.Reflection.BindingFlags.InvokeMethod, null, shell, new object[] { shortcutFilename });
                    if (shortcut != null)
                    {
                        string target = shortcut.GetType().InvokeMember("TargetPath", System.Reflection.BindingFlags.GetProperty, null, shortcut, null) as string;
                        string args = shortcut.GetType().InvokeMember("Arguments", System.Reflection.BindingFlags.GetProperty, null, shortcut, null) as string;
                        if (!string.IsNullOrEmpty(args)) arguments = args.Trim();
                        if (!string.IsNullOrEmpty(target) && (File.Exists(target) || Directory.Exists(target)))
                        {
                            targetPath = target;
                        }
                    }
                }
            }
            catch { }
        }

        public static string ResolveShortcutTarget(string shortcutFilename)
        {
            string target, args;
            ResolveShortcutInfo(shortcutFilename, out target, out args);
            return target;
        }

        public static string ConvertToPortablePath(string fullPath)
        {
            if (string.IsNullOrEmpty(fullPath)) return fullPath;
            string norm = fullPath.Replace('/', '\\');

            // Steam userdata\<SteamID3>\... -> %STEAM_USERDATA%\<steam-id>\...
            var stMatch = System.Text.RegularExpressions.Regex.Match(norm, @"^.*\\userdata\\(\d+)(?:\\(.*))?$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (stMatch.Success)
            {
                string rest = stMatch.Groups[2].Value ?? "";
                return string.IsNullOrEmpty(rest) ? @"%STEAM_USERDATA%\<steam-id>" : (@"%STEAM_USERDATA%\<steam-id>\" + rest);
            }

            string savedGames = GetKnownSavedGamesPath();
            string docs = GetKnownDocumentsPath();
            string localAppLow = GetKnownLocalAppDataLowPath();
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string programData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
            string publicDir = GetKnownPublicPath();
            string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

            var pairs = new List<Tuple<string, string>>();
            if (!string.IsNullOrEmpty(savedGames)) pairs.Add(new Tuple<string, string>(savedGames.TrimEnd('\\'), "%SAVEDGAMES%"));
            if (!string.IsNullOrEmpty(docs)) pairs.Add(new Tuple<string, string>(docs.TrimEnd('\\'), "%DOCUMENTS%"));
            if (!string.IsNullOrEmpty(localAppLow)) pairs.Add(new Tuple<string, string>(localAppLow.TrimEnd('\\'), "%LOCALAPPDATALOW%"));
            if (!string.IsNullOrEmpty(appData)) pairs.Add(new Tuple<string, string>(appData.TrimEnd('\\'), "%APPDATA%"));
            if (!string.IsNullOrEmpty(localAppData)) pairs.Add(new Tuple<string, string>(localAppData.TrimEnd('\\'), "%LOCALAPPDATA%"));
            if (!string.IsNullOrEmpty(programData)) pairs.Add(new Tuple<string, string>(programData.TrimEnd('\\'), "%PROGRAMDATA%"));
            if (!string.IsNullOrEmpty(publicDir)) pairs.Add(new Tuple<string, string>(publicDir.TrimEnd('\\'), "%PUBLIC%"));
            if (!string.IsNullOrEmpty(userProfile)) pairs.Add(new Tuple<string, string>(userProfile.TrimEnd('\\'), "%USERPROFILE%"));

            foreach (var p in pairs.OrderByDescending(x => x.Item1.Length))
            {
                if (HasPathPrefix(norm, p.Item1))
                    return p.Item2 + norm.Substring(p.Item1.Length);
            }

            return fullPath;
        }

        private static string NormalizeAlphaNum(string input)
        {
            if (string.IsNullOrEmpty(input)) return "";
            var sb = new StringBuilder(input.Length);
            foreach (char c in input)
            {
                if (char.IsLetterOrDigit(c)) sb.Append(char.ToLowerInvariant(c));
            }
            return sb.ToString();
        }

        private static bool IsRuntimeEngineSubfolder(string dirName)
        {
            if (string.IsNullOrEmpty(dirName)) return true;
            string n = NormalizeAlphaNum(dirName);
            switch (n)
            {
                case "internal":
                case "bin":
                case "lib":
                case "libs":
                case "locale":
                case "locales":
                case "resources":
                case "runtimes":
                case "nodemodules":
                case "pycache":
                case "x64":
                case "x86":
                case "amd64":
                case "win32":
                case "win64":
                case "assets":
                case "icons":
                case "fonts":
                case "shaders":
                case "docs":
                case "doc":
                case "help":
                case "licenses":
                case "legal":
                case "samples":
                case "examples":
                case "tests":
                case "test":
                case "tools":
                case "redist":
                case "vcredist":
                case "directx":
                case "dotnet":
                case "jre":
                case "jdk":
                case "java":
                case "python":
                case "cef":
                case "webview2":
                    return true;
                default:
                    return false;
            }
        }

        private static int ScorePortableSubfolder(string folderPath, DateTime exeWriteUtc, bool hasPortableMarker, bool isNamedDataFolder)
        {
            int score = 0;
            int configCount = 0;
            int directConfigCount = 0;
            int binCount = 0;
            bool newerThanExe = false;
            int scanned = 0;

            try
            {
                if (exeWriteUtc != DateTime.MinValue && Directory.GetLastWriteTimeUtc(folderPath) > exeWriteUtc.AddMinutes(5))
                    newerThanExe = true;

                var dirsToScan = new List<string> { folderPath };
                try
                {
                    foreach (var sub in Directory.GetDirectories(folderPath))
                    {
                        string sn = Path.GetFileName(sub);
                        if (!string.IsNullOrEmpty(sn) && !IsJunkSubfolder(sn) && !IsRuntimeEngineSubfolder(sn))
                            dirsToScan.Add(sub);
                        if (dirsToScan.Count >= 12) break;
                    }
                }
                catch { }

                foreach (var dir in dirsToScan)
                {
                    string[] files;
                    try { files = Directory.GetFiles(dir); }
                    catch { continue; }

                    foreach (var f in files)
                    {
                        if (++scanned > 200) break;
                        string name = Path.GetFileName(f).ToLowerInvariant();
                        string ext = Path.GetExtension(name);

                        if (ext == ".dll" || ext == ".exe" || ext == ".pyd" || ext == ".so" || ext == ".sys" || ext == ".ocx")
                        {
                            binCount++;
                            continue;
                        }

                        if (ext == ".ini" || ext == ".json" || ext == ".xml" || ext == ".yaml" || ext == ".yml" ||
                            ext == ".toml" || ext == ".cfg" || ext == ".conf" || ext == ".db" || ext == ".sqlite" ||
                            ext == ".sqlite3" || ext == ".dat" || ext == ".plist" || ext == ".prefs" || ext == ".sav" ||
                            ext == ".state" || ext == ".m3u" || ext == ".m3u8")
                        {
                            if (name == "package.json" || name == "manifest.json" || name == "tsconfig.json" ||
                                name.EndsWith(".deps.json") || name.EndsWith(".runtimeconfig.json"))
                                continue;

                            configCount++;
                            if (string.Equals(dir, folderPath, StringComparison.OrdinalIgnoreCase))
                                directConfigCount++;
                            if (!newerThanExe && exeWriteUtc != DateTime.MinValue)
                            {
                                try
                                {
                                    if (File.GetLastWriteTimeUtc(f) > exeWriteUtc.AddMinutes(5))
                                        newerThanExe = true;
                                }
                                catch { }
                            }
                        }
                    }
                    if (scanned > 200) break;
                }
            }
            catch { }

            // Container folders (e.g. "App\") with no direct configs should let BFS descend into "App\PortableData\"
            if (!isNamedDataFolder && directConfigCount == 0)
                return 0;

            if (configCount >= 1) score += 25;
            if (configCount >= 3) score += 15;
            if (newerThanExe) score += 30;
            if (hasPortableMarker && configCount > 0 && binCount == 0) score += 25;
            if (binCount > 0 && configCount == 0) score -= 100;
            else if (binCount > configCount * 3 && binCount > 5) score -= 40;

            return score;
        }

        private static bool IsIgnoredAutoDetectFolder(string dirName, string fullPath)
        {
            if (string.IsNullOrEmpty(dirName)) return true;
            string lower = dirName.ToLowerInvariant();

            // 1. Папки обновлений и инсталляторов (atk-hub-updater, discord_updater, updates, setup и т.д.)
            if (lower.Contains("updater") || lower.Contains("installer") || lower.Contains("setup") || 
                lower.EndsWith("-update") || lower.EndsWith("_update") || lower == "updates")
                return true;

            // 2. Отчеты об ошибках, дампы и телеметрия
            if (lower.Contains("crashpad") || lower.Contains("crashreport") || lower.Contains("telemetry") || 
                lower.Contains("error_reports") || lower.Contains("dumps"))
                return true;

            // 3. Браузерные кэши и кэши движков
            if (lower == "cache" || lower == "caches" || lower == "code cache" || lower == "gpucache" || 
                lower == "dawncache" || lower == "shadercache" || lower == "shader-cache" || lower == "ebwebview" || lower == "blob_storage")
                return true;

            // 4. Временные файлы, логи и загрузки
            if (lower == "temp" || lower == "tmp" || lower == "downloads" || lower == "packages" || lower == "logs")
                return true;

            // 5. Анализ содержимого директории
            try
            {
                if (Directory.Exists(fullPath))
                {
                    var entries = Directory.GetFileSystemEntries(fullPath);
                    if (entries.Length == 0) return true;

                    var files = Directory.GetFiles(fullPath);
                    var subdirs = Directory.GetDirectories(fullPath);

                    // Если папка содержит только установочные исполняемые файлы (installer.exe, setup.exe и т.д.)
                    if (subdirs.Length == 0 && files.Length > 0 && 
                        files.All(f => f.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || 
                                       f.EndsWith(".msi", StringComparison.OrdinalIgnoreCase) || 
                                       f.EndsWith(".nupkg", StringComparison.OrdinalIgnoreCase)))
                    {
                        return true;
                    }

                    // Если это папка установки программы в AppData\Local (содержит app-*, packages, Update.exe или Programs)
                    if (subdirs.Any(sd => Path.GetFileName(sd).StartsWith("app-", StringComparison.OrdinalIgnoreCase)) ||
                        subdirs.Any(sd => Path.GetFileName(sd).Equals("packages", StringComparison.OrdinalIgnoreCase)) ||
                        files.Any(f => Path.GetFileName(f).Equals("update.exe", StringComparison.OrdinalIgnoreCase)) ||
                        fullPath.IndexOf(@"\AppData\Local\Programs\", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        return true;
                    }

                    // Если в папке нет конфигов, а есть только кэш WebView2 (EBWebView) или браузерный кэш
                    bool hasConfig = false;
                    foreach (var f in files)
                    {
                        string ext = Path.GetExtension(f).ToLowerInvariant();
                        if (ext == ".json" || ext == ".yaml" || ext == ".yml" || ext == ".ini" || ext == ".xml" || ext == ".db" || ext == ".sqlite" || ext == ".cfg" || ext == ".conf")
                        {
                            string fn = Path.GetFileName(f).ToLowerInvariant();
                            if (fn != ".cookies" && !fn.Contains("log") && !fn.StartsWith("cache"))
                            {
                                hasConfig = true;
                                break;
                            }
                        }
                    }

                    if (!hasConfig)
                    {
                        // Если все подпапки являются кэшем (EBWebView, Cache, GPUCache)
                        if (subdirs.Length > 0 && subdirs.All(sd => {
                            string sdn = Path.GetFileName(sd).ToLowerInvariant();
                            return sdn == "ebwebview" || sdn == "cache" || sdn == "code cache" || sdn == "gpucache" || sdn == "dawncache" || sdn == "shadercache" || sdn == "shader-cache" || sdn == "blob_storage";
                        }))
                        {
                            return true;
                        }
                    }
                }
            }
            catch { }

            return false;
        }

        private static bool IsIgnoredEngineOrConfigFile(string fileName)
        {
            if (string.IsNullOrEmpty(fileName)) return true;
            string fn = fileName.ToLowerInvariant();

            // Системные файлы и драйверы движков Electron, Chromium, Vulkan, DirectX
            if (fn == "vk_swiftshader_icd.json" || fn.StartsWith("vulkan") || fn.StartsWith("swiftshader") ||
                fn == "package.json" || fn == "package-lock.json" || fn == "tsconfig.json" ||
                fn == "manifest.json" || fn.StartsWith("chrome") || fn.StartsWith("devtools") ||
                fn == "dxil.json" || fn == "d3dcompiler.json" || fn == "version.json" ||
                fn.Contains("license") || fn.Contains("log") || fn.EndsWith(".bak") ||
                fn == "installer.exe" || fn.EndsWith("setup.exe") || fn.EndsWith("updater.exe") || fn == "update.exe")
            {
                return true;
            }

            return false;
        }

        private static bool IsValidPortableConfigFile(string fileName)
        {
            if (string.IsNullOrEmpty(fileName)) return false;
            string fn = fileName.ToLowerInvariant();
            string ext = Path.GetExtension(fn);

            if (IsIgnoredEngineOrConfigFile(fn)) return false;

            // Разрешаем только типичные имена файлов конфигураций пользователя
            string nameOnly = Path.GetFileNameWithoutExtension(fn);
            if (nameOnly == "config" || nameOnly == "settings" || nameOnly == "options" || 
                nameOnly == "preferences" || nameOnly == "user" || nameOnly == "portable" || 
                nameOnly == "profiles" || nameOnly == "session" || nameOnly == "account" ||
                nameOnly == "userdata" || nameOnly == "wincmd" || nameOnly == "keymap" || nameOnly == "custom")
            {
                return true;
            }

            // Стандартные конфигурационные форматы ini/cfg/conf/yaml
            if (ext == ".ini" || ext == ".cfg" || ext == ".conf" || ext == ".yaml" || ext == ".yml")
            {
                if (!nameOnly.StartsWith("engine") && !nameOnly.StartsWith("system") && 
                    !nameOnly.StartsWith("default") && !nameOnly.StartsWith("base") &&
                    !nameOnly.Contains("driver") && !nameOnly.Contains("vulkan") &&
                    !nameOnly.Contains("swiftshader"))
                {
                    return true;
                }
            }

            return false;
        }

        public static bool IsRunningAsAdministrator()
        {
            try
            {
                using (var identity = System.Security.Principal.WindowsIdentity.GetCurrent())
                {
                    if (identity == null) return false;
                    var principal = new System.Security.Principal.WindowsPrincipal(identity);
                    return principal.IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
                }
            }
            catch { return false; }
        }

        public static bool RequiresAdminForItems(IEnumerable<BackupItem> items, bool includeSystemPaths = false)
        {
            if (items == null) return false;
            string programData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
            string pf64 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            string pf86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);

            foreach (var item in items)
            {
                if (item == null) continue;
                if (item.registryKeys != null)
                {
                    foreach (var rk in item.registryKeys)
                    {
                        if (string.IsNullOrWhiteSpace(rk)) continue;
                        string norm = NormalizeRegistryKeyPrefix(rk.Trim());
                        if (norm.StartsWith("HKEY_LOCAL_MACHINE\\", StringComparison.OrdinalIgnoreCase))
                            return true;
                    }
                }
                if (includeSystemPaths && item.paths != null)
                {
                    foreach (var rp in item.paths)
                    {
                        if (string.IsNullOrWhiteSpace(rp)) continue;
                        string exp = NormalizeComparablePath(rp);
                        if ((!string.IsNullOrEmpty(programData) && exp.StartsWith(programData, StringComparison.OrdinalIgnoreCase)) ||
                            (!string.IsNullOrEmpty(pf64) && exp.StartsWith(pf64, StringComparison.OrdinalIgnoreCase)) ||
                            (!string.IsNullOrEmpty(pf86) && exp.StartsWith(pf86, StringComparison.OrdinalIgnoreCase)))
                        {
                            return true;
                        }
                    }
                }
            }
            return false;
        }

        private static string NormalizeRegistryKeyPrefix(string rawKey)
        {
            if (string.IsNullOrWhiteSpace(rawKey)) return "";
            string k = rawKey.Trim().TrimEnd('\\');
            if (k.StartsWith("HKLM\\", StringComparison.OrdinalIgnoreCase))
                return "HKEY_LOCAL_MACHINE\\" + k.Substring(5);
            if (k.StartsWith("HKCU\\", StringComparison.OrdinalIgnoreCase))
                return "HKEY_CURRENT_USER\\" + k.Substring(5);
            return k;
        }

        private static bool IsJunkSubfolder(string dirName)
        {
            if (string.IsNullOrEmpty(dirName)) return true;
            string d = dirName.Trim().ToLowerInvariant();
            return d == "logs" || d == "log" || d == "cache" || d == "caches" ||
                   d == "code cache" || d == "gpucache" || d == "dawncache" ||
                   d == "shadercache" || d == "shader-cache" || d == "grshadercache" || d == "crashpad" ||
                   d == "crashes" || d == "profiler_data" || d == ".sentinel" ||
                   d == "crashdumps" || d == "crash-reports" || d == "temp" || d == "tmp" ||
                   d == "update" || d == "updates" || d == "installer" ||
                   d == "ebwebview" || d == "blob_storage" ||
                   d == "assets" || d == "libraries" || d == "meta" || d == "versions" ||
                   d == "runtimes" || d == "jre" || d == "jdk" || d == "java" ||
                   d == "webview2" || d == "cef" ||
                   d == ".fabric" || d == ".quilt" || d == ".mixin.out";
        }

        private static List<string> ExtractPathsFromArguments(string arguments)
        {
            var found = new List<string>();
            if (string.IsNullOrWhiteSpace(arguments)) return found;
            try
            {
                var matches = System.Text.RegularExpressions.Regex.Matches(arguments, "(?:--user-data-dir|--data-dir|--profile-dir|--config|-config)\\s*=\\s*\"([^\"]+)\"|(?:--user-data-dir|--data-dir|--profile-dir|--config|-config)\\s+\"([^\"]+)\"|(?:--user-data-dir|--data-dir|--profile-dir|--config|-config)(?:=|\\s+)([^\\s\"]+)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                foreach (System.Text.RegularExpressions.Match m in matches)
                {
                    for (int g = 1; g < m.Groups.Count; g++)
                    {
                        string val = m.Groups[g].Value;
                        if (string.IsNullOrWhiteSpace(val)) continue;
                        string exp = NormalizeComparablePath(val.Trim());
                        if (Directory.Exists(exp) || File.Exists(exp))
                            found.Add(exp);
                        break;
                    }
                }
            }
            catch { }
            return found;
        }

        private static void ParseBootstrapperConfigs(string exeDir, ProgramDetectionResult result)
        {
            if (string.IsNullOrEmpty(exeDir) || !Directory.Exists(exeDir) || result == null) return;
            string[] pathKeys = { "InstanceDir", "DataPath", "AppDataPath", "ConfigDir", "ConfigPath", "UserDataDir" };
            try
            {
                foreach (var fi in new DirectoryInfo(exeDir).GetFiles())
                {
                    string ext = fi.Extension.ToLowerInvariant();
                    if (ext != ".ini" && ext != ".cfg" && ext != ".json" && ext != ".xml") continue;
                    if (fi.Length > 512 * 1024 || IsIgnoredEngineOrConfigFile(fi.Name)) continue;

                    string content = "";
                    try { content = File.ReadAllText(fi.FullName, Encoding.UTF8); } catch { continue; }
                    if (string.IsNullOrWhiteSpace(content)) continue;

                    foreach (var pk in pathKeys)
                    {
                        var matches = System.Text.RegularExpressions.Regex.Matches(content,
                            "(?:^|[\\r\\n,])\\s*(?:\"" + pk + "\"\\s*:\\s*\"([^\"]+)\"|" + pk + "\\s*=\\s*([^\\r\\n;\"]+)|<" + pk + ">([^<]+)</" + pk + ">)",
                            System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                        foreach (System.Text.RegularExpressions.Match m in matches)
                        {
                            for (int g = 1; g < m.Groups.Count; g++)
                            {
                                string rawVal = (m.Groups[g].Value ?? "").Trim();
                                if (string.IsNullOrEmpty(rawVal)) continue;
                                string expVal = Environment.ExpandEnvironmentVariables(rawVal.Replace("\\\\", "\\"));
                                if (!Path.IsPathRooted(expVal))
                                {
                                    try { expVal = Path.GetFullPath(Path.Combine(exeDir, expVal)); } catch { }
                                }
                                if (Directory.Exists(expVal) || File.Exists(expVal))
                                    AddUniquePath(result.Paths, ConvertToPortablePath(expVal));
                                break;
                            }
                        }
                    }

                    var regMatches = System.Text.RegularExpressions.Regex.Matches(content,
                        "(?:^|[\\r\\n,])\\s*(?:\"RegistryKey\"\\s*:\\s*\"([^\"]+)\"|RegistryKey\\s*=\\s*([^\\r\\n;\"]+)|<RegistryKey>([^<]+)</RegistryKey>)",
                        System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                    foreach (System.Text.RegularExpressions.Match m in regMatches)
                    {
                        for (int g = 1; g < m.Groups.Count; g++)
                        {
                            string rawReg = (m.Groups[g].Value ?? "").Trim().Replace("\\\\", "\\");
                            if (!string.IsNullOrEmpty(rawReg))
                            {
                                AddUniqueRegKey(result.RegistryKeys, rawReg);
                                break;
                            }
                        }
                    }
                }
            }
            catch { }
        }

        private static bool IsGenericCompanyTerm(string term)
        {
            if (string.IsNullOrWhiteSpace(term)) return true;
            string t = term.Trim().ToLowerInvariant();
            return t == "microsoft" || t == "microsoft corporation" || t == "windows" ||
                   t == "google" || t == "adobe" || t == "oracle" ||
                   t == "intel" || t == "amd" || t == "nvidia" ||
                   t == "valve" || t == "valve corporation";
        }

        private static string NormalizeComparablePath(string path)
        {
            if (string.IsNullOrEmpty(path)) return "";
            try { return ExpandPortablePath(path).Replace('/', '\\').TrimEnd('\\'); }
            catch (Exception ex)
            {
                Log("Ошибка нормализации пути (" + path + "): " + ex.Message);
                return path.Replace('/', '\\').TrimEnd('\\');
            }
        }

        private static void AddUniquePath(List<string> paths, string candidate)
        {
            if (paths == null || string.IsNullOrWhiteSpace(candidate)) return;
            string normCand = NormalizeComparablePath(candidate);
            if (string.IsNullOrEmpty(normCand)) return;

            foreach (var existing in paths)
            {
                string normEx = NormalizeComparablePath(existing);
                if (normEx.Equals(normCand, StringComparison.OrdinalIgnoreCase))
                    return;
                // Do not add broad parent folder if a targeted subfolder under it was already added
                if (normEx.StartsWith(normCand + "\\", StringComparison.OrdinalIgnoreCase))
                    return;
            }
            paths.Add(candidate);
        }

        private static void AddUniqueRegKey(List<string> keys, string candidate)
        {
            if (keys == null || string.IsNullOrWhiteSpace(candidate)) return;
            string norm = NormalizeRegistryKeyPrefix(candidate);
            if (string.IsNullOrEmpty(norm)) return;
            if (!keys.Any(x => NormalizeRegistryKeyPrefix(x).Equals(norm, StringComparison.OrdinalIgnoreCase)))
                keys.Add(norm);
        }

        public static ProgramDetectionResult DetectProgramData(string exeOrLnkPath)
        {
            var result = new ProgramDetectionResult();
            if (string.IsNullOrEmpty(exeOrLnkPath)) return result;

            string targetPath;
            string lnkArgs;
            ResolveShortcutInfo(exeOrLnkPath, out targetPath, out lnkArgs);
            result.ExePath = targetPath;

            string exeName = Path.GetFileNameWithoutExtension(targetPath);
            string exeDir = File.Exists(targetPath) ? (Path.GetDirectoryName(targetPath) ?? "") : "";
            string prodName = "";
            string compName = "";
            string origName = "";
            string internalName = "";
            string desc = "";

            if (File.Exists(targetPath))
            {
                try
                {
                    var vi = FileVersionInfo.GetVersionInfo(targetPath);
                    prodName = (vi.ProductName ?? "").Trim();
                    compName = (vi.CompanyName ?? "").Trim();
                    origName = Path.GetFileNameWithoutExtension((vi.OriginalFilename ?? "").Trim());
                    internalName = Path.GetFileNameWithoutExtension((vi.InternalName ?? "").Trim());
                    desc = (vi.FileDescription ?? "").Trim();
                }
                catch { }
            }

            // Определение наиболее точного человекочитаемого названия
            string cleanName = !string.IsNullOrEmpty(prodName) && !prodName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
                ? prodName
                : (!string.IsNullOrEmpty(desc) ? desc : exeName);

            result.SuggestedName = cleanName;
            result.SuggestedType = "App";
            result.SuggestedDescription = I18n.CurrentLanguage == "en" ? "Application settings and profiles" : "Настройки и профили приложения";

            foreach (var argPath in ExtractPathsFromArguments(lnkArgs))
            {
                AddUniquePath(result.Paths, ConvertToPortablePath(argPath));
            }

            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string programData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
            string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            string savedGames = Path.Combine(userProfile, "Saved Games");
            string localLow = Path.Combine(userProfile, "AppData", "LocalLow");

            var searchTerms = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (!string.IsNullOrEmpty(exeName)) searchTerms.Add(exeName);
            if (!string.IsNullOrEmpty(cleanName)) searchTerms.Add(cleanName);
            if (!string.IsNullOrEmpty(prodName)) searchTerms.Add(prodName);
            if (!string.IsNullOrEmpty(compName)) searchTerms.Add(compName);
            if (!string.IsNullOrEmpty(origName)) searchTerms.Add(origName);
            if (!string.IsNullOrEmpty(internalName)) searchTerms.Add(internalName);

            // Очищенные варианты (без пробелов, без тире, в нижнем регистре)
            var cleanTerms = searchTerms.Select(t => t.Replace(" ", "").Replace("-", "").Replace("_", "")).Where(t => t.Length >= 3).ToList();
            foreach (var ct in cleanTerms) searchTerms.Add(ct);

            // 1. Точные правила для популярных программ и утилит кастомизации Windows (не обрывают дальнейший поиск)
            string exeLower = exeName.ToLowerInvariant();
            string prodLower = cleanName.ToLowerInvariant();
            bool isObsStudio = exeLower.Contains("obs") || prodLower.Contains("obs studio");

            // Windhawk (с анализом windhawk.ini, ModsSource и HKLM/HKCU реестра)
            if (exeLower == "windhawk" || prodLower.Contains("windhawk"))
            {
                result.SuggestedName = "Windhawk";
                result.SuggestedDescription = I18n.CurrentLanguage == "en"
                    ? "Windhawk mods (ModsSource), settings and configuration"
                    : "Моды Windhawk (ModsSource), их параметры и конфигурация";

                string whIni = !string.IsNullOrEmpty(exeDir) ? Path.Combine(exeDir, "windhawk.ini") : "";
                string iniPortable = "0";
                string iniAppDataPath = "";
                string iniRegKey = "";

                if (!string.IsNullOrEmpty(whIni) && File.Exists(whIni))
                {
                    AddUniquePath(result.Paths, whIni);
                    try
                    {
                        foreach (var rawLine in File.ReadAllLines(whIni, Encoding.UTF8))
                        {
                            string line = rawLine.Trim();
                            if (string.IsNullOrEmpty(line) || line.StartsWith(";") || line.StartsWith("#") || line.StartsWith("[")) continue;
                            int eq = line.IndexOf('=');
                            if (eq <= 0) continue;
                            string k = line.Substring(0, eq).Trim();
                            string v = line.Substring(eq + 1).Trim();
                            if (k.Equals("Portable", StringComparison.OrdinalIgnoreCase)) iniPortable = v;
                            else if (k.Equals("AppDataPath", StringComparison.OrdinalIgnoreCase)) iniAppDataPath = v;
                            else if (k.Equals("RegistryKey", StringComparison.OrdinalIgnoreCase)) iniRegKey = v;
                        }
                    }
                    catch { }
                }

                string portableDataDir = !string.IsNullOrEmpty(exeDir) ? Path.Combine(exeDir, "Data") : "";
                if (iniPortable == "1" || (!string.IsNullOrEmpty(portableDataDir) && Directory.Exists(portableDataDir)))
                {
                    string modsSrc = Path.Combine(portableDataDir, "ModsSource");
                    string settingsIni = Path.Combine(portableDataDir, "Settings.ini");
                    string engineMods = Path.Combine(portableDataDir, "Engine", "Mods");
                    bool anyAdded = false;
                    if (Directory.Exists(modsSrc)) { AddUniquePath(result.Paths, modsSrc); anyAdded = true; }
                    if (File.Exists(settingsIni)) { AddUniquePath(result.Paths, settingsIni); anyAdded = true; }
                    if (Directory.Exists(engineMods)) { AddUniquePath(result.Paths, engineMods); anyAdded = true; }
                    if (!anyAdded && Directory.Exists(portableDataDir)) AddUniquePath(result.Paths, portableDataDir);
                }
                else
                {
                    string rawDataPath = !string.IsNullOrEmpty(iniAppDataPath)
                        ? iniAppDataPath
                        : Path.Combine(programData, "Windhawk");
                    string expandedData = NormalizeComparablePath(rawDataPath);
                    string modsSrc = Path.Combine(expandedData, "ModsSource");
                    string engineMods = Path.Combine(expandedData, "Engine", "Mods");
                    bool anyAdded = false;
                    if (Directory.Exists(modsSrc)) { AddUniquePath(result.Paths, ConvertToPortablePath(modsSrc)); anyAdded = true; }
                    if (Directory.Exists(engineMods)) { AddUniquePath(result.Paths, ConvertToPortablePath(engineMods)); anyAdded = true; }
                    if (!anyAdded && Directory.Exists(expandedData)) AddUniquePath(result.Paths, ConvertToPortablePath(expandedData));

                    string regToUse = !string.IsNullOrEmpty(iniRegKey) ? iniRegKey : @"HKEY_LOCAL_MACHINE\SOFTWARE\Windhawk";
                    AddUniqueRegKey(result.RegistryKeys, regToUse);
                    using (var wowKey = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\Windhawk"))
                    {
                        if (wowKey != null && (wowKey.SubKeyCount > 0 || wowKey.ValueCount > 0))
                            AddUniqueRegKey(result.RegistryKeys, @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Windhawk");
                    }
                }
            }
            // Prism Launcher
            else if (exeLower.Contains("prismlauncher") || prodLower.Contains("prism launcher"))
            {
                result.SuggestedName = "Prism Launcher";
                result.SuggestedDescription = I18n.CurrentLanguage == "en"
                    ? "Prism Launcher configs, accounts, icons and modpack instances"
                    : "Конфигурация, аккаунты, иконки и сборки с мирами Prism Launcher";

                var prismRoots = new List<string>();
                if (!string.IsNullOrEmpty(exeDir) && File.Exists(Path.Combine(exeDir, "prismlauncher.cfg")))
                    prismRoots.Add(exeDir);
                string roamingPrism = Path.Combine(appData, "PrismLauncher");
                if (Directory.Exists(roamingPrism)) prismRoots.Add(roamingPrism);
                string scoopPrism = Path.Combine(userProfile, "scoop", "persist", "prismlauncher");
                if (Directory.Exists(scoopPrism)) prismRoots.Add(scoopPrism);

                foreach (var root in prismRoots.Distinct(StringComparer.OrdinalIgnoreCase))
                {
                    string cfgFile = Path.Combine(root, "prismlauncher.cfg");
                    string accFile = Path.Combine(root, "accounts.json");
                    string iconsDir = Path.Combine(root, "icons");
                    string instDir = Path.Combine(root, "instances");

                    if (File.Exists(cfgFile))
                    {
                        AddUniquePath(result.Paths, ConvertToPortablePath(cfgFile));
                        ParseBootstrapperConfigs(root, result);
                    }
                    if (File.Exists(accFile)) AddUniquePath(result.Paths, ConvertToPortablePath(accFile));
                    if (Directory.Exists(iconsDir)) AddUniquePath(result.Paths, ConvertToPortablePath(iconsDir));
                    if (Directory.Exists(instDir)) AddUniquePath(result.Paths, ConvertToPortablePath(instDir));
                }
            }
            // MultiMC
            else if (exeLower.Contains("multimc") || prodLower.Contains("multimc"))
            {
                result.SuggestedName = "MultiMC";
                result.SuggestedDescription = I18n.CurrentLanguage == "en"
                    ? "MultiMC config, accounts and instances"
                    : "Конфигурация, аккаунты и сборки MultiMC";
                foreach (var root in new[] { exeDir, Path.Combine(appData, "MultiMC") })
                {
                    if (string.IsNullOrEmpty(root) || !Directory.Exists(root)) continue;
                    string cfgF = Path.Combine(root, "multimc.cfg");
                    string accF = Path.Combine(root, "accounts.json");
                    string icoD = Path.Combine(root, "icons");
                    string insD = Path.Combine(root, "instances");
                    if (File.Exists(cfgF)) AddUniquePath(result.Paths, ConvertToPortablePath(cfgF));
                    if (File.Exists(accF)) AddUniquePath(result.Paths, ConvertToPortablePath(accF));
                    if (Directory.Exists(icoD)) AddUniquePath(result.Paths, ConvertToPortablePath(icoD));
                    if (Directory.Exists(insD)) AddUniquePath(result.Paths, ConvertToPortablePath(insD));
                }
            }
            // Modrinth App
            else if (exeLower.Contains("modrinth") || prodLower.Contains("modrinth"))
            {
                result.SuggestedName = "Modrinth App";
                result.SuggestedDescription = I18n.CurrentLanguage == "en"
                    ? "Modrinth App profiles, settings and worlds"
                    : "Профили, моды и миры Modrinth App";
                foreach (var mr in new[] { Path.Combine(appData, "ModrinthApp"), Path.Combine(appData, "com.modrinth.theseus") })
                {
                    if (Directory.Exists(mr)) AddUniquePath(result.Paths, ConvertToPortablePath(mr));
                }
            }
            // ATLauncher
            else if (exeLower.Contains("atlauncher") || prodLower.Contains("atlauncher"))
            {
                result.SuggestedName = "ATLauncher";
                result.SuggestedDescription = I18n.CurrentLanguage == "en"
                    ? "ATLauncher configs and instances"
                    : "Конфигурации и сборки ATLauncher";
                foreach (var root in new[] { exeDir, Path.Combine(appData, "ATLauncher") })
                {
                    if (string.IsNullOrEmpty(root) || !Directory.Exists(root)) continue;
                    string cfgD = Path.Combine(root, "configs");
                    string insD = Path.Combine(root, "instances");
                    if (Directory.Exists(cfgD)) AddUniquePath(result.Paths, ConvertToPortablePath(cfgD));
                    if (Directory.Exists(insD)) AddUniquePath(result.Paths, ConvertToPortablePath(insD));
                }
            }
            // ExplorerPatcher
            else if (exeLower.Contains("explorerpatcher") || exeLower.StartsWith("ep_") || prodLower.Contains("explorerpatcher"))
            {
                string epDir = Path.Combine(appData, "ExplorerPatcher");
                if (Directory.Exists(epDir)) AddUniquePath(result.Paths, ConvertToPortablePath(epDir));
                AddUniqueRegKey(result.RegistryKeys, @"HKEY_CURRENT_USER\Software\ExplorerPatcher");
                result.SuggestedDescription = I18n.CurrentLanguage == "en" ? "ExplorerPatcher taskbar and shell settings" : "Настройки панели задач и оболочки ExplorerPatcher";
            }
            // StartAllBack / StartIsBack
            else if (exeLower.Contains("startallback") || exeLower.Contains("startisback") || prodLower.Contains("startallback") || prodLower.Contains("startisback"))
            {
                string sabDir = Path.Combine(localAppData, "StartAllBack");
                if (Directory.Exists(sabDir)) AddUniquePath(result.Paths, ConvertToPortablePath(sabDir));
                AddUniqueRegKey(result.RegistryKeys, @"HKEY_CURRENT_USER\Software\StartIsBack");
                using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\StartAllBack"))
                {
                    if (k != null) AddUniqueRegKey(result.RegistryKeys, @"HKEY_CURRENT_USER\Software\StartAllBack");
                }
                result.SuggestedDescription = I18n.CurrentLanguage == "en" ? "StartAllBack / StartIsBack menu and taskbar tweaks" : "Настройки меню «Пуск» и панели задач StartAllBack / StartIsBack";
            }
            // Rainmeter
            else if (exeLower.Contains("rainmeter") || prodLower.Contains("rainmeter"))
            {
                string rmApp = Path.Combine(appData, "Rainmeter");
                string rmSkins = Path.Combine(docs, "Rainmeter", "Skins");
                if (Directory.Exists(rmApp)) AddUniquePath(result.Paths, ConvertToPortablePath(rmApp));
                if (Directory.Exists(rmSkins)) AddUniquePath(result.Paths, ConvertToPortablePath(rmSkins));
                result.SuggestedDescription = I18n.CurrentLanguage == "en" ? "Rainmeter skins, layouts and Rainmeter.ini" : "Скины, макеты и конфигурация Rainmeter";
            }
            // MicaForEveryone
            else if (exeLower.Contains("micaforeveryone") || prodLower.Contains("mica for everyone") || prodLower.Contains("micaforeveryone"))
            {
                string micaDir = Path.Combine(localAppData, "Mica For Everyone");
                if (Directory.Exists(micaDir)) AddUniquePath(result.Paths, ConvertToPortablePath(micaDir));
                result.SuggestedDescription = I18n.CurrentLanguage == "en" ? "MicaForEveryone backdrop rules and configuration" : "Правила оформления окон MicaForEveryone";
            }
            // TranslucentTB
            else if (exeLower.Contains("translucenttb") || prodLower.Contains("translucenttb"))
            {
                string ttbRoaming = Path.Combine(appData, "TranslucentTB");
                if (Directory.Exists(ttbRoaming)) AddUniquePath(result.Paths, ConvertToPortablePath(ttbRoaming));
                try
                {
                    string pkgs = Path.Combine(localAppData, "Packages");
                    if (Directory.Exists(pkgs))
                    {
                        foreach (var pkgDir in Directory.GetDirectories(pkgs, "28017CharlesMilette.TranslucentTB_*"))
                        {
                            string ls = Path.Combine(pkgDir, "LocalState");
                            if (Directory.Exists(ls)) AddUniquePath(result.Paths, ConvertToPortablePath(ls));
                        }
                    }
                }
                catch { }
                result.SuggestedDescription = I18n.CurrentLanguage == "en" ? "TranslucentTB taskbar appearance settings" : "Настройки прозрачности панели задач TranslucentTB";
            }
            // Open-Shell
            else if (exeLower.Contains("openshell") || exeLower.Contains("classicstart") || prodLower.Contains("open-shell") || prodLower.Contains("open shell"))
            {
                string osDir = Path.Combine(localAppData, "OpenShell");
                if (Directory.Exists(osDir)) AddUniquePath(result.Paths, ConvertToPortablePath(osDir));
                AddUniqueRegKey(result.RegistryKeys, @"HKEY_CURRENT_USER\Software\OpenShell");
                result.SuggestedDescription = I18n.CurrentLanguage == "en" ? "Open-Shell Start menu and Explorer settings" : "Настройки меню и проводника Open-Shell";
            }
            // Winaero Tweaker
            else if (exeLower.Contains("winaero") || prodLower.Contains("winaero tweaker"))
            {
                string wtDir = Path.Combine(appData, "Winaero Tweaker");
                if (Directory.Exists(wtDir)) AddUniquePath(result.Paths, ConvertToPortablePath(wtDir));
                AddUniqueRegKey(result.RegistryKeys, @"HKEY_CURRENT_USER\Software\Winaero Tweaker");
                result.SuggestedDescription = I18n.CurrentLanguage == "en" ? "Winaero Tweaker configuration and bookmarks" : "Конфигурация и настройки Winaero Tweaker";
            }
            // Microsoft PowerToys
            else if (exeLower.Contains("powertoys") || prodLower.Contains("powertoys"))
            {
                string ptDir = Path.Combine(localAppData, "Microsoft", "PowerToys");
                if (Directory.Exists(ptDir)) AddUniquePath(result.Paths, ConvertToPortablePath(ptDir));
                result.SuggestedDescription = I18n.CurrentLanguage == "en" ? "Microsoft PowerToys modules and settings" : "Модули и параметры Microsoft PowerToys";
            }
            // Voicemeeter
            else if (exeLower.Contains("voicemeeter") || prodLower.Contains("voicemeeter"))
            {
                string vmDocs = Path.Combine(docs, "Voicemeeter");
                if (Directory.Exists(vmDocs)) AddUniquePath(result.Paths, ConvertToPortablePath(vmDocs));
                AddUniqueRegKey(result.RegistryKeys, @"HKEY_CURRENT_USER\Software\VB-Audio\VoiceMeeter");
                result.SuggestedDescription = "Настройки микшера, пресеты эквалайзера и макросы";
            }
            // Clash Verge
            else if (exeLower.Contains("clash-verge") || prodLower.Contains("clash verge"))
            {
                string cvApp = Path.Combine(appData, "io.github.clash-verge-rev.clash-verge-rev");
                if (Directory.Exists(cvApp)) AddUniquePath(result.Paths, ConvertToPortablePath(cvApp));
                result.SuggestedDescription = "Подписки, прокси-серверы, правила для Discord и Chrome";
            }
            // ATK HUB
            else if (exeLower.Contains("atk hub") || prodLower.Contains("atk hub") || exeLower == "atk-hub" || prodLower == "atk-hub" || exeLower.Contains("atkhub"))
            {
                string atkApp = Path.Combine(appData, "ATK-HUB");
                if (Directory.Exists(atkApp)) AddUniquePath(result.Paths, ConvertToPortablePath(atkApp));
                result.SuggestedDescription = "Настройки и профили мыши / клавиатуры ATK HUB";
            }
            // Telegram / AyuGram
            else if (exeLower.Contains("telegram") || exeLower.Contains("ayugram") || prodLower.Contains("telegram") || prodLower.Contains("ayugram"))
            {
                string tdata1 = Path.Combine(appData, "Telegram Desktop", "tdata");
                string tdata2 = Path.Combine(appData, "AyuGram", "tdata");
                if (Directory.Exists(tdata1)) AddUniquePath(result.Paths, ConvertToPortablePath(tdata1));
                if (Directory.Exists(tdata2)) AddUniquePath(result.Paths, ConvertToPortablePath(tdata2));
                result.SuggestedDescription = "Сессии, аккаунты и настройки мессенджера (папка tdata)";
            }
            // Discord
            else if (exeLower.Contains("discord") || prodLower.Contains("discord"))
            {
                string discRoaming = Path.Combine(appData, "discord");
                if (Directory.Exists(discRoaming)) AddUniquePath(result.Paths, ConvertToPortablePath(discRoaming));
                AddUniqueRegKey(result.RegistryKeys, @"HKEY_CURRENT_USER\Software\Discord");
                result.SuggestedDescription = "Профиль, настройки и сессии Discord";
            }
            // qBittorrent
            else if (exeLower.Contains("qbittorrent") || prodLower.Contains("qbittorrent"))
            {
                string qbRoaming = Path.Combine(appData, "qBittorrent");
                if (Directory.Exists(qbRoaming)) AddUniquePath(result.Paths, ConvertToPortablePath(qbRoaming));
                string qbLocal = Path.Combine(localAppData, "qBittorrent");
                if (Directory.Exists(qbLocal)) AddUniquePath(result.Paths, ConvertToPortablePath(qbLocal));
                AddUniqueRegKey(result.RegistryKeys, @"HKEY_CURRENT_USER\Software\qBittorrent");
                result.SuggestedDescription = "Торрент-раздачи, статистика, настройки скорости и портов";
            }
            // OBS Studio
            else if (isObsStudio)
            {
                result.SuggestedName = "OBS Studio";
                result.SuggestedDescription = I18n.CurrentLanguage == "en"
                    ? "OBS Studio scenes, profiles, plugins config, and referenced media assets"
                    : "Сцены, профили, настройки плагинов и внешние медиафайлы (фото/видео/оверлеи) OBS Studio";

                string obsRoaming = Path.Combine(appData, "obs-studio");
                if (Directory.Exists(obsRoaming)) AddUniquePath(result.Paths, ConvertToPortablePath(obsRoaming));

                // Portable mode (obsRoot\config\obs-studio)
                if (!string.IsNullOrEmpty(exeDir))
                {
                    string obsRoot = exeDir.TrimEnd('\\', '/');
                    string normExeDir = obsRoot.ToLowerInvariant();
                    if (normExeDir.EndsWith("\\bin\\64bit") || normExeDir.EndsWith("\\bin\\32bit"))
                    {
                        try { obsRoot = Directory.GetParent(Directory.GetParent(obsRoot).FullName).FullName; } catch { }
                    }

                    string portableCfg = Path.Combine(obsRoot, "config", "obs-studio");
                    string argsLower = (lnkArgs ?? "").ToLowerInvariant();
                    bool hasPortableFlag = File.Exists(Path.Combine(obsRoot, "portable_mode.txt"))
                        || File.Exists(Path.Combine(obsRoot, "obs_portable_mode.txt"))
                        || File.Exists(Path.Combine(obsRoot, "portable_mode"))
                        || argsLower.Contains("--portable")
                        || argsLower.Contains(" -p")
                        || argsLower.StartsWith("-p");
                    if ((hasPortableFlag || Directory.Exists(portableCfg)) && Directory.Exists(portableCfg))
                    {
                        AddUniquePath(result.Paths, ConvertToPortablePath(portableCfg));
                    }
                }

                // System-wide third-party plugins in %PROGRAMDATA%\obs-studio\plugins
                string obsProgDataPlugins = Path.Combine(programData, "obs-studio", "plugins");
                if (Directory.Exists(obsProgDataPlugins))
                {
                    try
                    {
                        if (Directory.GetFileSystemEntries(obsProgDataPlugins).Length > 0)
                            AddUniquePath(result.Paths, ConvertToPortablePath(obsProgDataPlugins));
                    }
                    catch { }
                }
            }
            // Notepad++
            else if (exeLower.Contains("notepad++") || prodLower.Contains("notepad++"))
            {
                string nppRoaming = Path.Combine(appData, "Notepad++");
                if (Directory.Exists(nppRoaming)) AddUniquePath(result.Paths, ConvertToPortablePath(nppRoaming));
                AddUniqueRegKey(result.RegistryKeys, @"HKEY_CURRENT_USER\Software\Notepad++");
                result.SuggestedDescription = "Сессии открытых файлов, плагины и стили подсветки";
            }
            // 7-Zip
            else if (exeLower.Contains("7z") || prodLower.Contains("7-zip"))
            {
                AddUniqueRegKey(result.RegistryKeys, @"HKEY_CURRENT_USER\Software\7-Zip");
                result.SuggestedDescription = "Ассоциации файлов и настройки архиватора";
            }
            // VS Code
            else if (exeLower == "code" || prodLower.Contains("visual studio code"))
            {
                string codeUser = Path.Combine(appData, "Code", "User");
                if (Directory.Exists(codeUser)) AddUniquePath(result.Paths, ConvertToPortablePath(codeUser));
                result.SuggestedDescription = "Пользовательские настройки settings.json, горячие клавиши и сниппеты";
            }
            // Spotify
            else if (exeLower.Contains("spotify") || prodLower.Contains("spotify"))
            {
                string spotRoaming = Path.Combine(appData, "Spotify", "Users");
                if (Directory.Exists(spotRoaming)) AddUniquePath(result.Paths, ConvertToPortablePath(spotRoaming));
                result.SuggestedDescription = "Офлайн-настройки и профили Spotify";
            }
            // Total Commander
            else if (exeLower.Contains("totalcmd") || prodLower.Contains("total commander"))
            {
                string tcRoaming = Path.Combine(appData, "GHISLER");
                if (Directory.Exists(tcRoaming)) AddUniquePath(result.Paths, ConvertToPortablePath(tcRoaming));
                result.SuggestedDescription = "Конфигурация wincmd.ini, FTP-соединения и горячие клавиши";
            }

            // Уровень 2: Парсинг локальных конфигов-перенаправителей (Bootstrapper Configs)
            ParseBootstrapperConfigs(exeDir, result);

            // Уровень 3: Portable и Scoop (папка с .exe вне Program Files / Windows + %USERPROFILE%\scoop\persist\<app>)
            if (File.Exists(targetPath) && !string.IsNullOrEmpty(exeDir) && Directory.Exists(exeDir))
            {
                try
                {
                    string pf64 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
                    string pf86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
                    string winDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
                    bool inSystemProtectedDir =
                        (!string.IsNullOrEmpty(pf64) && exeDir.StartsWith(pf64, StringComparison.OrdinalIgnoreCase)) ||
                        (!string.IsNullOrEmpty(pf86) && exeDir.StartsWith(pf86, StringComparison.OrdinalIgnoreCase)) ||
                        (!string.IsNullOrEmpty(winDir) && exeDir.StartsWith(winDir, StringComparison.OrdinalIgnoreCase));

                    if (!inSystemProtectedDir)
                    {
                        var normalizedPortableNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                        {
                            "data", "appdata", "portabledata", "config", "configs", "configuration", "settings",
                            "profile", "profiles", "presets", "themes", "skins", "mods", "modssource",
                            "plugins", "scripts", "saves", "save", "savedata", "instances",
                            "userdata", "tdata", "user", "state", "storage", "prefs", "preferences",
                            "playlists", "db", "database"
                        };

                        bool hasPortableMarker =
                            File.Exists(Path.Combine(exeDir, "portable")) ||
                            File.Exists(Path.Combine(exeDir, "portable.txt")) ||
                            File.Exists(Path.Combine(exeDir, "portable.dat")) ||
                            File.Exists(Path.Combine(exeDir, ".portable"));
                        DateTime exeWriteUtc = DateTime.MinValue;
                        try { exeWriteUtc = File.GetLastWriteTimeUtc(targetPath); } catch { }

                        // Recursive BFS up to depth 6 so even deeply nested portable layouts are found cleanly
                        var queue = new Queue<Tuple<string, int>>();
                        foreach (var subDir in Directory.GetDirectories(exeDir))
                            queue.Enqueue(Tuple.Create(subDir, 1));

                        int visitedDirs = 0;
                        while (queue.Count > 0 && visitedDirs < 120)
                        {
                            var item = queue.Dequeue();
                            string curDir = item.Item1;
                            int depth = item.Item2;
                            visitedDirs++;

                            string dirName = Path.GetFileName(curDir);
                            if (string.IsNullOrEmpty(dirName) || IsJunkSubfolder(dirName) || IsRuntimeEngineSubfolder(dirName)) continue;
                            if (IsIgnoredAutoDetectFolder(dirName, curDir)) continue;

                            string normName = NormalizeAlphaNum(dirName);
                            bool isNamedDataFolder = normalizedPortableNames.Contains(normName);
                            int score = isNamedDataFolder ? 50 : 0;
                            score += ScorePortableSubfolder(curDir, exeWriteUtc, hasPortableMarker, isNamedDataFolder);

                            if (score >= 45)
                            {
                                AddUniquePath(result.Paths, ConvertToPortablePath(curDir));
                                continue; // Already captured this data folder; no need to descend into it
                            }

                            if (depth < 6)
                            {
                                try
                                {
                                    foreach (var childDir in Directory.GetDirectories(curDir))
                                        queue.Enqueue(Tuple.Create(childDir, depth + 1));
                                }
                                catch { }
                            }
                        }

                        var dirInfo = new DirectoryInfo(exeDir);
                        foreach (var f in dirInfo.GetFiles())
                        {
                            string ext = f.Extension.ToLowerInvariant();
                            if (ext == ".ini" || ext == ".json" || ext == ".xml" || ext == ".yaml" || ext == ".yml" ||
                                ext == ".toml" || ext == ".cfg" || ext == ".conf" || ext == ".db" || ext == ".sqlite")
                            {
                                if (IsValidPortableConfigFile(f.Name) || ext == ".toml" || ext == ".db" || ext == ".sqlite")
                                {
                                    AddUniquePath(result.Paths, f.FullName);
                                }
                            }
                        }
                    }
                }
                catch { }
            }

            try
            {
                string scoopPersist = Path.Combine(userProfile, "scoop", "persist");
                if (Directory.Exists(scoopPersist))
                {
                    foreach (var sd in Directory.GetDirectories(scoopPersist))
                    {
                        string dirName = Path.GetFileName(sd);
                        if (string.IsNullOrEmpty(dirName) || IsJunkSubfolder(dirName)) continue;
                        foreach (var term in searchTerms)
                        {
                            if (term.Length < 3) continue;
                            if (dirName.Equals(term, StringComparison.OrdinalIgnoreCase) || dirName.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                AddUniquePath(result.Paths, ConvertToPortablePath(sd));
                                break;
                            }
                        }
                    }
                }
            }
            catch { }

            // Уровень 4: Профили пользователя и общие данные ОС (Roaming, Local, LocalLow, ProgramData, Documents, Saved Games + CompanyName\ProductName)
            var baseDirs = new string[] { appData, localAppData, localLow, programData, docs, savedGames };
            foreach (var baseDir in baseDirs)
            {
                if (string.IsNullOrEmpty(baseDir) || !Directory.Exists(baseDir)) continue;
                bool isProgramData = !string.IsNullOrEmpty(programData) && baseDir.Equals(programData, StringComparison.OrdinalIgnoreCase);

                try
                {
                    var subDirs = Directory.GetDirectories(baseDir);
                    foreach (var sd in subDirs)
                    {
                        string dirName = Path.GetFileName(sd);
                        if (string.IsNullOrEmpty(dirName)) continue;
                        if (IsJunkSubfolder(dirName) || IsIgnoredAutoDetectFolder(dirName, sd)) continue;

                        bool matched = false;
                        foreach (var term in searchTerms)
                        {
                            if (term.Length < 3) continue;
                            if (isProgramData && IsGenericCompanyTerm(term)) continue;
                            if (dirName.Equals(term, StringComparison.OrdinalIgnoreCase) ||
                                dirName.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                matched = true;
                                break;
                            }
                        }

                        if (matched)
                        {
                            try
                            {
                                if (Directory.GetFileSystemEntries(sd).Length > 0)
                                {
                                    AddUniquePath(result.Paths, ConvertToPortablePath(sd));
                                }
                            }
                            catch { }
                        }
                    }

                    // Вложенная структура CompanyName\ProductName
                    if (!string.IsNullOrEmpty(compName) && !string.IsNullOrEmpty(cleanName))
                    {
                        string[] prodCandidates = new string[] { cleanName, exeName, prodName }.Where(x => !string.IsNullOrEmpty(x)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
                        foreach (var pCand in prodCandidates)
                        {
                            string nested = Path.Combine(baseDir, compName, pCand);
                            if (Directory.Exists(nested) && !IsIgnoredAutoDetectFolder(pCand, nested))
                            {
                                try
                                {
                                    if (Directory.GetFileSystemEntries(nested).Length > 0)
                                        AddUniquePath(result.Paths, ConvertToPortablePath(nested));
                                }
                                catch { }
                            }
                        }
                    }
                }
                catch { }
            }

            // Уровень 5: UWP / Microsoft Store / MSIX контейнеры (%LOCALAPPDATA%\Packages\*)
            try
            {
                string packagesRoot = Path.Combine(localAppData, "Packages");
                if (Directory.Exists(packagesRoot))
                {
                    foreach (var pkgDir in Directory.GetDirectories(packagesRoot))
                    {
                        string pkgName = Path.GetFileName(pkgDir);
                        if (string.IsNullOrEmpty(pkgName)) continue;
                        bool matched = false;
                        foreach (var term in searchTerms)
                        {
                            if (term.Length < 4 || IsGenericCompanyTerm(term)) continue;
                            if (pkgName.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                matched = true;
                                break;
                            }
                        }
                        if (!matched) continue;

                        foreach (var stateSub in new[] { "LocalState", "RoamingState", "Settings" })
                        {
                            string stateDir = Path.Combine(pkgDir, stateSub);
                            if (Directory.Exists(stateDir))
                            {
                                try
                                {
                                    if (Directory.GetFileSystemEntries(stateDir).Length > 0)
                                        AddUniquePath(result.Paths, ConvertToPortablePath(stateDir));
                                }
                                catch { }
                            }
                        }
                    }
                }
            }
            catch { }

            // Уровень 6: Реестр Windows (HKCU\Software, HKLM\SOFTWARE, HKLM\SOFTWARE\WOW6432Node, включая Company\Product)
            Action<Microsoft.Win32.RegistryKey, string, bool> scanRegHive = (hiveRoot, subPath, isHklm) =>
            {
                try
                {
                    using (var softKey = hiveRoot.OpenSubKey(subPath))
                    {
                        if (softKey == null) return;
                        string rootPrefix = isHklm ? "HKEY_LOCAL_MACHINE\\" + subPath + "\\" : "HKEY_CURRENT_USER\\" + subPath + "\\";
                        foreach (var subKeyName in softKey.GetSubKeyNames())
                        {
                            if (IsJunkSubfolder(subKeyName)) continue;
                            bool matched = false;
                            foreach (var term in searchTerms)
                            {
                                if (term.Length < 3) continue;
                                if (isHklm && IsGenericCompanyTerm(term)) continue;
                                if (subKeyName.Equals(term, StringComparison.OrdinalIgnoreCase) ||
                                    subKeyName.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0)
                                {
                                    matched = true;
                                    break;
                                }
                            }

                            if (matched)
                            {
                                try
                                {
                                    using (var k = softKey.OpenSubKey(subKeyName))
                                    {
                                        if (k != null && (k.SubKeyCount > 0 || k.ValueCount > 0))
                                            AddUniqueRegKey(result.RegistryKeys, rootPrefix + subKeyName);
                                    }
                                }
                                catch { AddUniqueRegKey(result.RegistryKeys, rootPrefix + subKeyName); }
                            }
                        }

                        if (!string.IsNullOrEmpty(compName) && !string.IsNullOrEmpty(cleanName))
                        {
                            using (var compKey = softKey.OpenSubKey(compName))
                            {
                                if (compKey != null)
                                {
                                    foreach (var pCand in new[] { cleanName, exeName, prodName }.Where(x => !string.IsNullOrEmpty(x)).Distinct(StringComparer.OrdinalIgnoreCase))
                                    {
                                        try
                                        {
                                            using (var pk = compKey.OpenSubKey(pCand))
                                            {
                                                if (pk != null && (pk.SubKeyCount > 0 || pk.ValueCount > 0))
                                                    AddUniqueRegKey(result.RegistryKeys, rootPrefix + compName + "\\" + pCand);
                                            }
                                        }
                                        catch { }
                                    }
                                }
                            }
                        }
                    }
                }
                catch { }
            };
            scanRegHive(Microsoft.Win32.Registry.CurrentUser, "Software", false);
            scanRegHive(Microsoft.Win32.Registry.LocalMachine, "SOFTWARE", true);
            scanRegHive(Microsoft.Win32.Registry.LocalMachine, "SOFTWARE\\WOW6432Node", true);

            // Формирование итогового статуса
            int pathsCount = result.Paths.Count;
            int regCount = result.RegistryKeys.Count;

            if (pathsCount > 0 || regCount > 0)
            {
                result.StatusMessage = string.Format(
                    I18n.CurrentLanguage == "en"
                        ? "✅ Found: {0} settings folder(s) and {1} registry key(s) for \"{2}\"!"
                        : "✅ Найдено: {0} папок настроек и {1} веток реестра для «{2}»!",
                    pathsCount, regCount, cleanName);
            }
            else
            {
                result.StatusMessage = string.Format(
                    I18n.CurrentLanguage == "en"
                        ? "ℹ️ Program \"{0}\" was detected, but no settings folders were found in standard locations. Specify paths manually."
                        : "ℹ️ Программа «{0}» определена, но папки настроек в стандартных местах не найдены. Укажите путь вручную.",
                    cleanName);
            }

            if (isObsStudio)
            {
                try
                {
                    var obsDirs = GetObsConfigDirs(result.Paths);
                    var obsAssets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    var obsPlugins = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    foreach (var od in obsDirs)
                    {
                        foreach (var a in CollectObsReferencedAssets(od)) obsAssets.Add(a.originalPath);
                        foreach (var p in CollectObsThirdPartyPlugins(od)) obsPlugins.Add(p);
                    }
                    if (obsAssets.Count > 0 || obsPlugins.Count > 0)
                    {
                        result.StatusMessage += Environment.NewLine + string.Format(
                            I18n.CurrentLanguage == "en"
                                ? "📸 External media assets in scenes: {0}, third-party plugins: {1} (will be backed up automatically)."
                                : "📸 Внешних медиафайлов из сцен: {0}, сторонних плагинов: {1} (будут сохранены автоматически).",
                            obsAssets.Count, obsPlugins.Count);
                    }
                }
                catch { }
            }

            return result;
        }
    }

    public class ThemePresetInfo
    {
        public string Name;
        public string AccentHex;
        public string BackgroundHex;
        public string TextHex;
        public bool IsLight;
    }

    public static class AppearanceHelper
    {
        public static List<ThemePresetInfo> GetThemePresets()
        {
            return new List<ThemePresetInfo>
            {
                new ThemePresetInfo { Name = "ClearCore Midnight", AccentHex = "#818CF8", BackgroundHex = "#0F1117", TextHex = "#F1F5F9", IsLight = false },
                new ThemePresetInfo { Name = "Ube Chiffon", AccentHex = "#B69CF0", BackgroundHex = "#17141F", TextHex = "#F6F0F2", IsLight = false },
                new ThemePresetInfo { Name = "Cyber Cyan", AccentHex = "#38BDF8", BackgroundHex = "#0B1220", TextHex = "#F0F9FF", IsLight = false },
                new ThemePresetInfo { Name = "Emerald Dark", AccentHex = "#34D399", BackgroundHex = "#0C1514", TextHex = "#ECFDF5", IsLight = false },
                new ThemePresetInfo { Name = "Rose Dusk", AccentHex = "#FB7185", BackgroundHex = "#191217", TextHex = "#FFF1F2", IsLight = false },
                new ThemePresetInfo { Name = "Clean Daylight", AccentHex = "#4F46E5", BackgroundHex = "#F1F5F9", TextHex = "#0F172A", IsLight = true },
                new ThemePresetInfo { Name = "Matcha", AccentHex = "#78B159", BackgroundHex = "#0E140F", TextHex = "#ECFDF5", IsLight = false },
                new ThemePresetInfo { Name = "Espresso Amore", AccentHex = "#C68B59", BackgroundHex = "#140F0C", TextHex = "#FDF8F3", IsLight = false },
                new ThemePresetInfo { Name = "Butterfly Pea", AccentHex = "#60A5FA", BackgroundHex = "#0D1220", TextHex = "#EFF6FF", IsLight = false },
                new ThemePresetInfo { Name = "Cherry", AccentHex = "#F43F5E", BackgroundHex = "#180D11", TextHex = "#FFF1F2", IsLight = false },
                new ThemePresetInfo { Name = "Earl Grey", AccentHex = "#94A3B8", BackgroundHex = "#121417", TextHex = "#F1F5F9", IsLight = false },
                new ThemePresetInfo { Name = "Neon Cyberpunk", AccentHex = "#FACC15", BackgroundHex = "#111018", TextHex = "#FEFCE8", IsLight = false },
                new ThemePresetInfo { Name = "Macaron", AccentHex = "#F472B6", BackgroundHex = "#171016", TextHex = "#FDF2F8", IsLight = false },
                new ThemePresetInfo { Name = "Trick or Treat", AccentHex = "#FB923C", BackgroundHex = "#16100B", TextHex = "#FFF7ED", IsLight = false },
                new ThemePresetInfo { Name = "Mint", AccentHex = "#2DD4BF", BackgroundHex = "#0C1616", TextHex = "#F0FDFA", IsLight = false },
                new ThemePresetInfo { Name = "Licorice", AccentHex = "#EF4444", BackgroundHex = "#0B0B0D", TextHex = "#F8FAFC", IsLight = false },
                new ThemePresetInfo { Name = "Blueberry", AccentHex = "#6366F1", BackgroundHex = "#0D1021", TextHex = "#EEF2FF", IsLight = false },
                new ThemePresetInfo { Name = "Tangerine Dreams", AccentHex = "#F97316", BackgroundHex = "#18110B", TextHex = "#FFF7ED", IsLight = false },
                new ThemePresetInfo { Name = "Honey", AccentHex = "#EAB308", BackgroundHex = "#16130A", TextHex = "#FEFCE8", IsLight = false },
                new ThemePresetInfo { Name = "Plum Praline", AccentHex = "#A855F7", BackgroundHex = "#140E1A", TextHex = "#FAF5FF", IsLight = false },
                new ThemePresetInfo { Name = "Lime", AccentHex = "#84CC16", BackgroundHex = "#0F150A", TextHex = "#F7FEE7", IsLight = false },
                new ThemePresetInfo { Name = "Oat", AccentHex = "#D6BFA6", BackgroundHex = "#151310", TextHex = "#FAF7F2", IsLight = false },
                new ThemePresetInfo { Name = "Cinnamon", AccentHex = "#D97706", BackgroundHex = "#16100B", TextHex = "#FFFBEB", IsLight = false },
                new ThemePresetInfo { Name = "Dragon Fruit", AccentHex = "#EC4899", BackgroundHex = "#180D14", TextHex = "#FDF2F8", IsLight = false },
                new ThemePresetInfo { Name = "Peach", AccentHex = "#FDA4AF", BackgroundHex = "#181112", TextHex = "#FFF1F2", IsLight = false },
                new ThemePresetInfo { Name = "Yuzu", AccentHex = "#FDE047", BackgroundHex = "#15140A", TextHex = "#FEFCE8", IsLight = false },
                new ThemePresetInfo { Name = "Cotton Candy", AccentHex = "#F9A8D4", BackgroundHex = "#161119", TextHex = "#FDF2F8", IsLight = false },
                new ThemePresetInfo { Name = "Piña Paraíso", AccentHex = "#FBBF24", BackgroundHex = "#15130B", TextHex = "#FFFBEB", IsLight = false }
            };
        }

        public static bool ResolveIsLight(AppConfig cfg)
        {
            if (cfg == null) return false;
            string mode = string.IsNullOrEmpty(cfg.themeMode) ? cfg.theme : cfg.themeMode;
            if (mode == "light") return true;
            if (mode == "system")
            {
                try
                {
                    using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                    {
                        if (key != null)
                        {
                            object val = key.GetValue("AppsUseLightTheme");
                            if (val != null) return Convert.ToInt32(val) == 1;
                        }
                    }
                }
                catch { }
            }
            return false;
        }

        public static System.Windows.Media.Color ParseHexColor(string hex, System.Windows.Media.Color fallback)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(hex)) return fallback;
                string h = hex.Trim().TrimStart('#');
                if (h.Length == 6)
                {
                    byte r = Convert.ToByte(h.Substring(0, 2), 16);
                    byte g = Convert.ToByte(h.Substring(2, 2), 16);
                    byte b = Convert.ToByte(h.Substring(4, 2), 16);
                    return System.Windows.Media.Color.FromRgb(r, g, b);
                }
                if (h.Length == 8)
                {
                    byte a = Convert.ToByte(h.Substring(0, 2), 16);
                    byte r = Convert.ToByte(h.Substring(2, 2), 16);
                    byte g = Convert.ToByte(h.Substring(4, 2), 16);
                    byte b = Convert.ToByte(h.Substring(6, 2), 16);
                    return System.Windows.Media.Color.FromArgb(a, r, g, b);
                }
            }
            catch { }
            return fallback;
        }

        public static string ColorToHex(System.Windows.Media.Color c)
        {
            return string.Format("#{0:X2}{1:X2}{2:X2}", c.R, c.G, c.B);
        }

        public static System.Windows.Media.Color AdjustColor(System.Windows.Media.Color c, int delta)
        {
            int r = Math.Max(0, Math.Min(255, c.R + delta));
            int g = Math.Max(0, Math.Min(255, c.G + delta));
            int b = Math.Max(0, Math.Min(255, c.B + delta));
            return System.Windows.Media.Color.FromArgb(c.A, (byte)r, (byte)g, (byte)b);
        }

        public static System.Windows.Media.Imaging.BitmapImage BuildWallpaperSource(string filePath, string effect)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath)) return null;
            try
            {
                byte[] fileBytes = File.ReadAllBytes(filePath);
                using (var rawStream = new MemoryStream(fileBytes))
                using (var orig = new System.Drawing.Bitmap(rawStream))
                {
                    int maxDim = (effect == "dithering" || effect == "ascii" || effect == "halftone") ? 1280 : 1920;
                    int w = orig.Width;
                    int h = orig.Height;
                    if (w > maxDim || h > maxDim)
                    {
                        double ratio = Math.Min((double)maxDim / w, (double)maxDim / h);
                        w = Math.Max(1, (int)(w * ratio));
                        h = Math.Max(1, (int)(h * ratio));
                    }

                    using (var bmp = new System.Drawing.Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
                    {
                        using (var g = System.Drawing.Graphics.FromImage(bmp))
                        {
                            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                            g.DrawImage(orig, 0, 0, w, h);
                        }

                        if (effect == "dithering")
                        {
                            ApplyBayerDithering(bmp);
                            return BitmapToFrozenImage(bmp);
                        }
                        if (effect == "scanlines")
                        {
                            ApplyScanlines(bmp);
                            return BitmapToFrozenImage(bmp);
                        }
                        if (effect == "halftone")
                        {
                            using (var ht = ApplyHalftone(bmp))
                                return BitmapToFrozenImage(ht);
                        }
                        if (effect == "ascii")
                        {
                            using (var asc = ApplyAscii(bmp))
                                return BitmapToFrozenImage(asc);
                        }
                        return BitmapToFrozenImage(bmp);
                    }
                }
            }
            catch { return null; }
        }

        private static System.Windows.Media.Imaging.BitmapImage BitmapToFrozenImage(System.Drawing.Bitmap bmp)
        {
            using (var ms = new MemoryStream())
            {
                bmp.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
                ms.Position = 0;
                var bi = new System.Windows.Media.Imaging.BitmapImage();
                bi.BeginInit();
                bi.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
                bi.StreamSource = ms;
                bi.EndInit();
                bi.Freeze();
                return bi;
            }
        }

        private static void ApplyBayerDithering(System.Drawing.Bitmap bmp)
        {
            int[,] bayer = new int[4, 4]
            {
                {  0,  8,  2, 10 },
                { 12,  4, 14,  6 },
                {  3, 11,  1,  9 },
                { 15,  7, 13,  5 }
            };
            var rect = new System.Drawing.Rectangle(0, 0, bmp.Width, bmp.Height);
            var data = bmp.LockBits(rect, System.Drawing.Imaging.ImageLockMode.ReadWrite, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            try
            {
                int stride = data.Stride;
                int total = Math.Abs(stride) * bmp.Height;
                byte[] buf = new byte[total];
                Marshal.Copy(data.Scan0, buf, 0, total);
                for (int y = 0; y < bmp.Height; y++)
                {
                    int rowOffset = y * stride;
                    int by = y & 3;
                    for (int x = 0; x < bmp.Width; x++)
                    {
                        int idx = rowOffset + (x << 2);
                        int threshold = ((bayer[by, x & 3] - 8) * 14);
                        for (int c = 0; c < 3; c++)
                        {
                            int val = buf[idx + c] + threshold;
                            int quant = ((Math.Max(0, Math.Min(255, val)) + 31) >> 6) * 85;
                            buf[idx + c] = (byte)Math.Max(0, Math.Min(255, quant));
                        }
                    }
                }
                Marshal.Copy(buf, 0, data.Scan0, total);
            }
            finally { bmp.UnlockBits(data); }
        }

        private static void ApplyScanlines(System.Drawing.Bitmap bmp)
        {
            var rect = new System.Drawing.Rectangle(0, 0, bmp.Width, bmp.Height);
            var data = bmp.LockBits(rect, System.Drawing.Imaging.ImageLockMode.ReadWrite, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            try
            {
                int stride = data.Stride;
                int total = Math.Abs(stride) * bmp.Height;
                byte[] buf = new byte[total];
                Marshal.Copy(data.Scan0, buf, 0, total);
                for (int y = 0; y < bmp.Height; y++)
                {
                    if (y % 3 != 0) continue;
                    int rowOffset = y * stride;
                    for (int x = 0; x < bmp.Width; x++)
                    {
                        int idx = rowOffset + (x << 2);
                        buf[idx] = (byte)(buf[idx] * 0.42);
                        buf[idx + 1] = (byte)(buf[idx + 1] * 0.42);
                        buf[idx + 2] = (byte)(buf[idx + 2] * 0.42);
                    }
                }
                Marshal.Copy(buf, 0, data.Scan0, total);
            }
            finally { bmp.UnlockBits(data); }
        }

        private static System.Drawing.Bitmap ApplyHalftone(System.Drawing.Bitmap src)
        {
            int w = src.Width, h = src.Height;
            var dst = new System.Drawing.Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            var rect = new System.Drawing.Rectangle(0, 0, w, h);
            var data = src.LockBits(rect, System.Drawing.Imaging.ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            byte[] buf = new byte[Math.Abs(data.Stride) * h];
            Marshal.Copy(data.Scan0, buf, 0, buf.Length);
            int stride = data.Stride;
            src.UnlockBits(data);

            using (var g = System.Drawing.Graphics.FromImage(dst))
            {
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.Clear(System.Drawing.Color.FromArgb(14, 16, 22));
                int step = 8;
                for (int y = 0; y < h; y += step)
                {
                    for (int x = 0; x < w; x += step)
                    {
                        int sx = Math.Min(w - 1, x + step / 2);
                        int sy = Math.Min(h - 1, y + step / 2);
                        int idx = sy * stride + (sx << 2);
                        byte b = buf[idx], gr = buf[idx + 1], r = buf[idx + 2];
                        double lum = (0.299 * r + 0.587 * gr + 0.114 * b) / 255.0;
                        float diam = (float)(lum * (step - 0.5));
                        if (diam < 1.0f) continue;
                        using (var br = new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(255, r, gr, b)))
                        {
                            float cx = x + (step - diam) * 0.5f;
                            float cy = y + (step - diam) * 0.5f;
                            g.FillEllipse(br, cx, cy, diam, diam);
                        }
                    }
                }
            }
            return dst;
        }

        private static System.Drawing.Bitmap ApplyAscii(System.Drawing.Bitmap src)
        {
            int w = src.Width, h = src.Height;
            var dst = new System.Drawing.Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            var rect = new System.Drawing.Rectangle(0, 0, w, h);
            var data = src.LockBits(rect, System.Drawing.Imaging.ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            byte[] buf = new byte[Math.Abs(data.Stride) * h];
            Marshal.Copy(data.Scan0, buf, 0, buf.Length);
            int stride = data.Stride;
            src.UnlockBits(data);

            const string ramp = " .:-=+*#%@";
            using (var g = System.Drawing.Graphics.FromImage(dst))
            using (var font = new System.Drawing.Font("Consolas", 8f, System.Drawing.FontStyle.Bold))
            {
                g.Clear(System.Drawing.Color.FromArgb(12, 14, 20));
                int stepX = 8, stepY = 11;
                for (int y = 0; y < h; y += stepY)
                {
                    for (int x = 0; x < w; x += stepX)
                    {
                        int sx = Math.Min(w - 1, x + stepX / 2);
                        int sy = Math.Min(h - 1, y + stepY / 2);
                        int idx = sy * stride + (sx << 2);
                        byte b = buf[idx], gr = buf[idx + 1], r = buf[idx + 2];
                        double lum = (0.299 * r + 0.587 * gr + 0.114 * b) / 255.0;
                        int ci = Math.Max(0, Math.Min(ramp.Length - 1, (int)(lum * (ramp.Length - 1))));
                        if (ci == 0) continue;
                        using (var br = new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(255, r, gr, b)))
                        {
                            g.DrawString(ramp[ci].ToString(), font, br, x, y);
                        }
                    }
                }
            }
            return dst;
        }
    }

    public class ProgramDetectionResult
    {
        public string ExePath;
        public string SuggestedName;
        public string SuggestedType; // "App" or "Game"
        public string SuggestedDescription;
        public List<string> Paths = new List<string>();
        public List<string> RegistryKeys = new List<string>();
        public string StatusMessage;
    }

    public class AppUpdateInfo
    {
        public bool UpdateAvailable;
        public bool CheckSucceeded;
        public string CurrentVersion;
        public string LatestVersion;
        public string DownloadUrl;
        public string ReleaseUrl;
        public string ErrorMessage;
    }

    public static class UpdateManager
    {
        public const string CURRENT_VERSION = "1.0.8";
        public const string LATEST_RELEASE_API = "https://api.github.com/repos/CClearHub/ClearCore/releases/latest";
        public const string LATEST_RELEASE_WEB = "https://github.com/CClearHub/ClearCore/releases/latest";

        public static AppUpdateInfo CheckForUpdates()
        {
            var res = new AppUpdateInfo
            {
                UpdateAvailable = false,
                CheckSucceeded = false,
                CurrentVersion = CURRENT_VERSION,
                LatestVersion = CURRENT_VERSION,
                ReleaseUrl = LATEST_RELEASE_WEB
            };

            try
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12 | (SecurityProtocolType)12288 | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls;
                ServicePointManager.Expect100Continue = false;
            }
            catch (Exception spEx) { BackupEngine.Log("Предупреждение TLS при проверке обновлений: " + spEx.Message); }

            string remoteTag = null;
            string downloadUrl = null;
            string releaseUrl = LATEST_RELEASE_WEB;

            // 1. Primary: GitHub Releases API
            try
            {
                var req = (HttpWebRequest)WebRequest.Create(LATEST_RELEASE_API);
                req.Method = "GET";
                req.UserAgent = "ClearCore-Updater/" + CURRENT_VERSION;
                req.Accept = "application/vnd.github+json";
                req.Timeout = 10000;
                req.ReadWriteTimeout = 10000;

                using (var resp = (HttpWebResponse)req.GetResponse())
                using (var sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                {
                    string json = sr.ReadToEnd();
                    var ser = new JavaScriptSerializer();
                    var data = ser.Deserialize<Dictionary<string, object>>(json);
                    if (data != null)
                    {
                        remoteTag = data.ContainsKey("tag_name") ? Convert.ToString(data["tag_name"]) : "";
                        if (data.ContainsKey("html_url"))
                            releaseUrl = Convert.ToString(data["html_url"]);

                        if (data.ContainsKey("assets") && data["assets"] is System.Collections.IEnumerable)
                        {
                            foreach (var obj in (System.Collections.IEnumerable)data["assets"])
                            {
                                var asset = obj as Dictionary<string, object>;
                                if (asset == null) continue;
                                string assetName = asset.ContainsKey("name") ? Convert.ToString(asset["name"]) : "";
                                if (assetName.Equals("ClearCore.exe", StringComparison.OrdinalIgnoreCase) ||
                                    assetName.Equals("Savero.exe", StringComparison.OrdinalIgnoreCase))
                                {
                                    downloadUrl = asset.ContainsKey("browser_download_url") ? Convert.ToString(asset["browser_download_url"]) : "";
                                    break;
                                }
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                res.ErrorMessage = ex.Message;
            }

            // 2. Fallback: GitHub web redirect (immune to 60 req/hr API rate limits)
            if (string.IsNullOrEmpty(remoteTag) || string.IsNullOrEmpty(downloadUrl))
            {
                try
                {
                    var req = (HttpWebRequest)WebRequest.Create(LATEST_RELEASE_WEB);
                    req.Method = "HEAD";
                    req.UserAgent = "Mozilla/5.0 ClearCore-Updater/" + CURRENT_VERSION;
                    req.AllowAutoRedirect = true;
                    req.Timeout = 10000;
                    req.ReadWriteTimeout = 10000;

                    using (var resp = (HttpWebResponse)req.GetResponse())
                    {
                        string finalUrl = resp.ResponseUri != null ? resp.ResponseUri.AbsoluteUri : "";
                        int tagIdx = finalUrl.IndexOf("/releases/tag/", StringComparison.OrdinalIgnoreCase);
                        if (tagIdx >= 0)
                        {
                            string tagPart = finalUrl.Substring(tagIdx + "/releases/tag/".Length).Trim('/');
                            int qIdx = tagPart.IndexOf('?');
                            if (qIdx >= 0) tagPart = tagPart.Substring(0, qIdx);
                            if (!string.IsNullOrEmpty(tagPart))
                            {
                                remoteTag = tagPart;
                                releaseUrl = finalUrl;
                                downloadUrl = "https://github.com/CClearHub/ClearCore/releases/download/" + tagPart + "/ClearCore.exe";
                                res.ErrorMessage = null;
                            }
                        }
                    }
                }
                catch (Exception ex2)
                {
                    if (string.IsNullOrEmpty(res.ErrorMessage))
                        res.ErrorMessage = ex2.Message;
                }
            }

            if (!string.IsNullOrEmpty(remoteTag))
            {
                string cleanRemote = remoteTag.Trim().TrimStart('v', 'V');
                res.LatestVersion = cleanRemote;
                res.ReleaseUrl = releaseUrl;
                res.DownloadUrl = downloadUrl;
                res.CheckSucceeded = true;

                Version vLocal, vRemote;
                if (Version.TryParse(CURRENT_VERSION, out vLocal) && Version.TryParse(cleanRemote, out vRemote))
                {
                    res.UpdateAvailable = vRemote > vLocal && !string.IsNullOrEmpty(res.DownloadUrl);
                }
            }
            else if (!string.IsNullOrEmpty(res.ErrorMessage))
            {
                BackupEngine.Log("Ошибка проверки обновлений: " + res.ErrorMessage);
            }

            return res;
        }

        public static string DownloadAndApplyUpdate(string downloadUrl)
        {
            if (string.IsNullOrEmpty(downloadUrl))
                return "Download URL is empty.";

            try
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12 | (SecurityProtocolType)12288 | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls;
                ServicePointManager.Expect100Continue = false;
                string currentExe = Process.GetCurrentProcess().MainModule.FileName;
                string exeDir = Path.GetDirectoryName(currentExe) ?? "";
                string tempExe = Path.Combine(Path.GetTempPath(), "ClearCore_update.exe");
                string batPath = Path.Combine(Path.GetTempPath(), "clearcore_apply_update.bat");

                if (File.Exists(tempExe)) File.Delete(tempExe);

                var req = (HttpWebRequest)WebRequest.Create(downloadUrl);
                req.Method = "GET";
                req.UserAgent = "ClearCore-Updater/" + CURRENT_VERSION;
                req.AllowAutoRedirect = true;
                req.Timeout = 60000;

                using (var resp = (HttpWebResponse)req.GetResponse())
                using (var rs = resp.GetResponseStream())
                using (var fs = File.Create(tempExe))
                {
                    rs.CopyTo(fs);
                }

                var fi = new FileInfo(tempExe);
                if (!fi.Exists || fi.Length < 100000)
                    return "Downloaded file is incomplete or corrupted.";

                string bat = string.Join("\r\n", new[]
                {
                    "@echo off",
                    "chcp 65001 > nul",
                    "set /a tries=0",
                    ":retry",
                    "set /a tries+=1",
                    "ping 127.0.0.1 -n 2 > nul",
                    "move /y \"" + tempExe + "\" \"" + currentExe + "\" > nul 2>&1",
                    "if errorlevel 1 (",
                    "  if %tries% GEQ 30 goto fail",
                    "  goto retry",
                    ")",
                    "start \"\" /D \"" + exeDir + "\" \"" + currentExe + "\"",
                    "del \"%~f0\"",
                    "exit /b 0",
                    ":fail",
                    "start \"\" /D \"" + exeDir + "\" \"" + currentExe + "\"",
                    "del \"%~f0\""
                });
                File.WriteAllText(batPath, bat, new UTF8Encoding(false));

                var psi = new ProcessStartInfo
                {
                    FileName = "cmd.exe",
                    Arguments = "/c \"" + batPath + "\"",
                    CreateNoWindow = true,
                    UseShellExecute = false,
                    WindowStyle = ProcessWindowStyle.Hidden
                };
                Process.Start(psi);
                return null;
            }
            catch (Exception ex)
            {
                return ex.Message;
            }
        }
    }
}
