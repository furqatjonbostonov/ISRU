using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using UnityEngine;
using MarsOutpost.Core;
using MarsOutpost.Data;
using MarsOutpost.Gameplay;

namespace MarsOutpost.UI
{
    public static class MissionTelemetryExporter
    {
        public static string ExportAndOpenReport(
            string cadetName,
            int heroIdx,
            CadetSpecialization spec,
            bool survived,
            int sol,
            string reasonUz,
            string reasonEn,
            OutpostResourceSystem res,
            FieldMissionSystem missions)
        {
            string safeName = string.IsNullOrWhiteSpace(cadetName) ? "KADET" : cadetName.Trim().ToUpperInvariant();
            foreach (char ch in Path.GetInvalidFileNameChars())
                safeName = safeName.Replace(ch, '_');

            string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            string dir = (!string.IsNullOrEmpty(desktop) && Directory.Exists(desktop))
                ? desktop
                : Application.persistentDataPath;
            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");

            string csvName = $"Mars_Mission_Telemetry_{safeName}_{stamp}.csv";
            string htmlName = $"Mars_Mission_Report_{safeName}_{stamp}.html";
            string csvPath = Path.Combine(dir, csvName);
            string htmlPath = Path.Combine(dir, htmlName);

            WriteCsv(csvPath, res, sol);
            WriteHtml(htmlPath, csvName, safeName, heroIdx, spec, survived, sol, reasonUz, reasonEn, res, missions);

            try
            {
                Application.OpenURL("file:///" + htmlPath.Replace("\\", "/"));
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[WebReport] OpenURL error: " + ex.Message);
            }

            return htmlPath;
        }

        private static string TryLoadCertPngDataUri(string fileName)
        {
            try
            {
                string path = Path.Combine(Application.dataPath, "Resources", "Certificate", fileName);
                if (File.Exists(path))
                {
                    byte[] bytes = File.ReadAllBytes(path);
                    return "data:image/png;base64," + Convert.ToBase64String(bytes);
                }

                string resName = "Certificate/" + Path.GetFileNameWithoutExtension(fileName);
                var tex = Resources.Load<Texture2D>(resName);
                if (tex != null && tex.isReadable)
                {
                    return "data:image/png;base64," + Convert.ToBase64String(tex.EncodeToPNG());
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[WebReport] Asset encode skipped: " + ex.Message);
            }
            return "";
        }

        private static void WriteCsv(string csvPath, OutpostResourceSystem res, int sol)
        {
            var sb = new StringBuilder();
            sb.AppendLine("Sol,Label,Power_Pct,LifeSupport_Pct,Shielding_Pct,Science_Pct,RocketFuel_Pct,Morale_Pct");

            if (res != null && res.BlackBoxTimeline != null)
            {
                for (int i = 0; i < res.BlackBoxTimeline.Count; i++)
                {
                    var pt = res.BlackBoxTimeline[i];
                    sb.AppendLine($"{pt.sol},\"Sol {pt.sol}\",{pt.power:F1},{pt.life:F1},{pt.shield:F1},{pt.science:F1},{res.rocketFuel:F1},{res.crewMorale:F1}");
                }
            }

            if (res != null)
            {
                sb.AppendLine($"{sol},\"Final Snapshot\",{res.power:F1},{res.lifeSupport:F1},{res.shielding:F1},{res.scienceGoal:F1},{res.rocketFuel:F1},{res.crewMorale:F1}");
            }

            File.WriteAllText(csvPath, sb.ToString(), Encoding.UTF8);
        }

        private static void WriteHtml(
            string htmlPath,
            string csvFileName,
            string cadetName,
            int heroIdx,
            CadetSpecialization spec,
            bool survived,
            int sol,
            string reasonUz,
            string reasonEn,
            OutpostResourceSystem res,
            FieldMissionSystem missions)
        {
            string[] heroesUz = { "Leyla (Biolog)", "Jasur (Muhandis)", "Elena (Astronom)", "Timur (Rover Uchuvchisi)" };
            string[] heroesEn = { "Leyla (Biologist)", "Jasur (Engineer)", "Elena (Astronomer)", "Timur (Rover Pilot)" };
            string hero = LocalizationMgr.Pick(
                heroesUz[Mathf.Clamp(heroIdx, 0, heroesUz.Length - 1)],
                heroesEn[Mathf.Clamp(heroIdx, 0, heroesEn.Length - 1)]);

            string specName = spec switch
            {
                CadetSpecialization.BotanyLife => LocalizationMgr.Pick("Botanika & O2", "Botany & O2"),
                CadetSpecialization.SolarRobotics => LocalizationMgr.Pick("Quyosh & Rover", "Solar & Rover"),
                CadetSpecialization.ShieldEngineer => LocalizationMgr.Pick("Qalqon Muhandisi", "Shield Engineer"),
                _ => LocalizationMgr.Pick("Astrobiologiya", "Astrobiology")
            };

            int stars = 1;
            if (survived) stars++;
            if (res != null)
            {
                if (res.scienceGoal >= 40f) stars++;
                if (res.shielding >= 50f) stars++;
                if (res.rocketFuel >= 60f || sol >= 5) stars++;
            }
            string starIcons = new string('\u2605', Mathf.Clamp(stars, 1, 5)) + new string('\u2606', 5 - Mathf.Clamp(stars, 1, 5));

            string bgUri = TryLoadCertPngDataUri("MarsCertBackground.png");
            string crestUri = TryLoadCertPngDataUri("MarsCommanderCrest.png");

            float p = res != null ? res.power : 0f;
            float l = res != null ? res.lifeSupport : 0f;
            float sh = res != null ? res.shielding : 0f;
            float sci = res != null ? res.scienceGoal : 0f;
            float fuel = res != null ? res.rocketFuel : 0f;
            float mor = res != null ? res.crewMorale : 0f;
            int qCnt = missions != null ? missions.CompletedTotalCount : 0;
            int crys = res != null ? res.crystalsScannedCount : 0;

            string radState = sh >= 55f
                ? $"Safe ({sh:F0}%)"
                : (sh >= 30f ? $"Caution ({sh:F0}%)" : $"Critical ({sh:F0}%)");
            string rankTitle = survived ? "JUNIOR MARS COMMANDER" : "FIELD VETERAN";

            string svgChart = BuildSvgChart(res, sol);
            var lbEntries = CommanderLeaderboardStore.GetTopEntries();

            string certBgStyle = !string.IsNullOrEmpty(bgUri)
                ? $"background-image: linear-gradient(rgba(7,13,26,0.22), rgba(7,13,26,0.28)), url('{bgUri}'); background-size: 100% 100%; background-position: center;"
                : "background: radial-gradient(circle at 22% 35%, #112242 0%, #070d1a 72%); border: 3px solid #d4a656;";

            var sb = new StringBuilder();
            sb.AppendLine("<!DOCTYPE html><html lang='en'><head><meta charset='UTF-8'>");
            sb.AppendLine($"<title>Junior Mars Commander Certificate — {WebUtility.HtmlEncode(cadetName)}</title>");
            sb.AppendLine("<style>");
            sb.AppendLine("*{box-sizing:border-box;}");
            sb.AppendLine("body{margin:0;background:#050a14;color:#eef4ff;font-family:'Segoe UI',system-ui,-apple-system,sans-serif;padding:26px 18px;}");
            sb.AppendLine(".page{max-width:1120px;margin:0 auto;}");
            sb.AppendLine(".actions{display:flex;justify-content:space-between;align-items:center;margin-bottom:14px;}");
            sb.AppendLine(".action-btn{background:linear-gradient(135deg,#f97316,#ea580c);color:#fff;border:none;padding:10px 20px;border-radius:10px;font-weight:700;font-size:13px;cursor:pointer;box-shadow:0 6px 20px rgba(249,115,22,0.35);}");
            sb.AppendLine($".cert-frame{{position:relative;border-radius:14px;padding:42px 50px 44px;box-shadow:0 30px 90px rgba(0,0,0,0.85), inset 0 0 0 1px rgba(234,179,8,0.28);overflow:hidden;{certBgStyle}}}");
            sb.AppendLine(".cert-kicker{text-align:center;color:#f5c76e;font-size:12px;font-weight:800;letter-spacing:0.22em;text-transform:uppercase;margin-bottom:6px;text-shadow:0 2px 10px rgba(0,0,0,0.8);}");
            sb.AppendLine(".cert-grid{display:grid;grid-template-columns:270px 1fr;gap:28px;align-items:start;}");
            sb.AppendLine(".left-col{display:flex;flex-direction:column;align-items:center;gap:14px;}");
            sb.AppendLine(".crest-wrap{width:220px;height:220px;border-radius:50%;padding:4px;background:linear-gradient(135deg,#fde047,#b45309,#fef08a);box-shadow:0 0 38px rgba(234,179,8,0.40);}");
            sb.AppendLine(".crest-img{width:100%;height:100%;border-radius:50%;object-fit:cover;display:block;background:#0a1324;}");
            sb.AppendLine(".cmd-card{width:100%;background:rgba(13,22,42,0.92);border:1.5px solid rgba(234,179,8,0.45);border-radius:14px;padding:14px 12px;text-align:center;}");
            sb.AppendLine(".cmd-name{font-size:19px;font-weight:900;color:#fff;letter-spacing:0.06em;margin-bottom:4px;}");
            sb.AppendLine(".cmd-sub{font-size:12.5px;color:#cbd5e1;line-height:1.45;}");
            sb.AppendLine(".cmd-rank{margin-top:8px;font-size:11.5px;font-weight:800;color:#facc15;letter-spacing:0.08em;}");
            sb.AppendLine(".stars{font-size:17px;color:#fde047;letter-spacing:3px;margin-top:2px;}");
            sb.AppendLine(".verified-box{width:100%;background:linear-gradient(135deg,#13583a,#0c422a);border:1px solid #34d399;border-radius:12px;padding:12px 10px;text-align:center;}");
            sb.AppendLine(".verified-title{font-size:12px;font-weight:900;color:#a7f3d0;letter-spacing:0.06em;}");
            sb.AppendLine(".verified-sub{font-size:11px;color:#ecfdf5;margin-top:4px;opacity:0.92;}");
            sb.AppendLine(".right-col{position:relative;}");
            sb.AppendLine(".cert-title{font-size:28px;font-weight:900;color:#ffffff;margin:2px 0 8px;letter-spacing:0.02em;text-shadow:0 2px 14px rgba(0,0,0,0.7);}");
            sb.AppendLine(".cert-summary{font-size:14px;color:#dce8ff;margin:0 0 18px;line-height:1.5;}");
            sb.AppendLine(".stat-row{display:grid;grid-template-columns:repeat(4,1fr);gap:12px;margin-bottom:16px;}");
            sb.AppendLine(".stat-pill{background:rgba(15,24,44,0.92);border:1px solid rgba(56,189,248,0.28);border-radius:12px;padding:12px 10px;text-align:center;}");
            sb.AppendLine(".stat-lbl{font-size:10.5px;color:#93c5fd;font-weight:700;letter-spacing:0.08em;text-transform:uppercase;margin-bottom:5px;}");
            sb.AppendLine(".stat-val{font-size:17px;font-weight:900;}");
            sb.AppendLine(".report-card{position:relative;background:rgba(11,18,34,0.90);border:1px solid rgba(148,163,184,0.26);border-radius:14px;padding:16px 20px;min-height:230px;font-size:13px;line-height:1.55;}");
            sb.AppendLine(".sec-hdr{color:#67e8f9;font-weight:800;font-size:12.5px;letter-spacing:0.06em;margin:8px 0 4px;text-transform:uppercase;}");
            sb.AppendLine(".sec-hdr:first-child{margin-top:0;}");
            sb.AppendLine(".stamp{position:absolute;right:18px;bottom:14px;transform:rotate(-9deg);background:rgba(153,27,27,0.94);border:2.5px solid #fca5a5;border-radius:10px;padding:10px 18px;text-align:center;box-shadow:0 10px 26px rgba(0,0,0,0.65);pointer-events:none;}");
            sb.AppendLine(".stamp-top{font-size:13px;font-weight:900;color:#fff;letter-spacing:0.10em;}");
            sb.AppendLine(".stamp-bot{font-size:11px;font-weight:800;color:#fecaca;letter-spacing:0.12em;margin-top:2px;}");
            sb.AppendLine(".dash{margin-top:26px;background:#0b1326;border:1px solid #1e355d;border-radius:16px;padding:24px 28px;}");
            sb.AppendLine("h2{font-size:14px;color:#38bdf8;text-transform:uppercase;letter-spacing:.10em;margin:20px 0 10px;}");
            sb.AppendLine(".chart-box{background:#0f1b36;border:1px solid #223b66;border-radius:12px;padding:16px;}");
            sb.AppendLine("table{width:100%;border-collapse:collapse;background:#091122;border-radius:10px;overflow:hidden;margin-top:8px;}");
            sb.AppendLine("th,td{padding:10px 14px;border-bottom:1px solid #1a2d4f;text-align:left;font-size:13px;}");
            sb.AppendLine("th{background:#122242;color:#7dd3fc;}");
            sb.AppendLine("@media print{body{background:#050a14;padding:0;-webkit-print-color-adjust:exact;print-color-adjust:exact;}.no-print{display:none!important;}}");
            sb.AppendLine("@media (max-width:860px){.cert-grid{grid-template-columns:1fr;}.stat-row{grid-template-columns:repeat(2,1fr);}}");
            sb.AppendLine("</style></head><body><div class='page'>");

            sb.AppendLine("<div class='actions no-print'>");
            sb.AppendLine($"<div style='font-size:12px;color:#94a3b8'>NASA / JPL JEZERO CRATER ARCHIVE • CSV: <code style='color:#7dd3fc'>{WebUtility.HtmlEncode(csvFileName)}</code></div>");
            sb.AppendLine("<button class='action-btn' onclick='window.print()'>Print / Save Certificate PDF</button>");
            sb.AppendLine("</div>");

            // === ROYAL CERTIFICATE CARD MATCHING IN-GAME DIPLOMA ===
            sb.AppendLine("<div class='cert-frame'>");
            sb.AppendLine("<div class='cert-kicker'>NASA PERSEVERANCE OUTPOST • JEZERO KRATERI RASMIY DIPLOMI</div>");
            sb.AppendLine("<div class='cert-grid'>");

            // Left column: Crest + Commander Card + Verified Badge
            sb.AppendLine("<div class='left-col'>");
            sb.AppendLine("<div class='crest-wrap'>");
            if (!string.IsNullOrEmpty(crestUri))
                sb.AppendLine($"<img class='crest-img' src='{crestUri}' alt='Mars Commander Crest'/>");
            else
                sb.AppendLine("<div class='crest-img' style='display:flex;align-items:center;justify-content:center;font-size:52px;color:#facc15'>&#9733;</div>");
            sb.AppendLine("</div>");

            sb.AppendLine("<div class='cmd-card'>");
            sb.AppendLine($"<div class='cmd-name'>{WebUtility.HtmlEncode(cadetName)}</div>");
            sb.AppendLine($"<div class='cmd-sub'>{WebUtility.HtmlEncode(hero)}<br>{WebUtility.HtmlEncode(specName)}</div>");
            sb.AppendLine($"<div class='cmd-rank'>{rankTitle}</div>");
            sb.AppendLine($"<div class='stars'>{starIcons}</div>");
            sb.AppendLine("</div>");

            sb.AppendLine("<div class='verified-box'>");
            sb.AppendLine("<div class='verified-title'>NASA VERIFIED BADGE</div>");
            sb.AppendLine("<div class='verified-sub'>Validated with NASA DONKI &amp; OSDR Datasets</div>");
            sb.AppendLine("</div>");
            sb.AppendLine("</div>");

            // Right column: Title + Summary + 4 Stat Pills + Mission Report + Tilted Stamp
            sb.AppendLine("<div class='right-col'>");
            string certTitle = survived
                ? LocalizationMgr.Pick($"JUNIOR MARS COMMANDER SERTIFIKATI — {cadetName}", $"JUNIOR MARS COMMANDER CERTIFICATE — {cadetName}")
                : LocalizationMgr.Pick($"NASA MISSIYA HISOBOTI (SOL {sol}) — {cadetName}", $"NASA MISSION REPORT (SOL {sol}) — {cadetName}");
            sb.AppendLine($"<div class='cert-title'>{WebUtility.HtmlEncode(certTitle)}</div>");
            sb.AppendLine($"<p class='cert-summary'>{WebUtility.HtmlEncode(LocalizationMgr.Pick(reasonUz, reasonEn))}</p>");

            sb.AppendLine("<div class='stat-row'>");
            sb.AppendLine($"<div class='stat-pill'><div class='stat-lbl'>SOL NATIJASI</div><div class='stat-val' style='color:#fbbf24'>{sol}/7 Sol</div></div>");
            sb.AppendLine($"<div class='stat-pill'><div class='stat-lbl'>RADIATSIYA</div><div class='stat-val' style='color:#38bdf8'>{WebUtility.HtmlEncode(radState)}</div></div>");
            sb.AppendLine($"<div class='stat-pill'><div class='stat-lbl'>ILMIY NATIJA</div><div class='stat-val' style='color:#c084fc'>{sci:F0}% • {qCnt} Q</div></div>");
            sb.AppendLine($"<div class='stat-pill'><div class='stat-lbl'>YOQILG'I / HAYOT</div><div class='stat-val' style='color:#4ade80'>{fuel:F0}% • {l:F0}%</div></div>");
            sb.AppendLine("</div>");

            sb.AppendLine("<div class='report-card'>");
            sb.AppendLine("<div class='sec-hdr'>HAQIQIY NASA MISSIYA TA'SIRI HISOBOTI</div>");
            string sabLine = fuel >= 100f
                ? LocalizationMgr.Pick("Sabatier Yoqilg'isi (100%): Yerga qaytish uchun to'liq tayyor.", "Sabatier Fuel (100%): Ready for Earth return.")
                : LocalizationMgr.Pick($"Sabatier Yoqilg'isi ({fuel:F0}%/100%): Yerga qaytish uchun yana ~{Mathf.Max(1, Mathf.CeilToInt((100f - fuel) * 0.25f))} Sol ISRU sintezi.", $"Sabatier Fuel ({fuel:F0}%/100%): ~{Mathf.Max(1, Mathf.CeilToInt((100f - fuel) * 0.25f))} Sols ISRU remaining.");
            sb.AppendLine($"<div>• {WebUtility.HtmlEncode(sabLine)}</div>");
            sb.AppendLine($"<div>• SuperCam Kristallar: {crys} ta • Bunker: {(res != null ? res.bunkerUsedCount : 0)} • EVA Ta'mir: {(res != null ? res.evaRepairsCount : 0)} • Kayfiyat: {mor:F0}%</div>");

            if (res != null && res.TimeCapsuleUz.Count > 0)
            {
                sb.AppendLine("<div class='sec-hdr'>XOTIRA KAPSULASI VA ARTEFAKTLAR</div>");
                for (int i = 0; i < res.TimeCapsuleUz.Count; i++)
                    sb.AppendLine($"<div>• {WebUtility.HtmlEncode(LocalizationMgr.Pick(res.TimeCapsuleUz[i], res.TimeCapsuleEn[i]))}</div>");
            }

            if (res != null && res.DecisionHistory.Count > 0)
            {
                sb.AppendLine("<div class='sec-hdr'>QARORLAR VA OQIBATLAR TARIXI</div>");
                int start = Mathf.Max(0, res.DecisionHistory.Count - 4);
                for (int i = start; i < res.DecisionHistory.Count; i++)
                {
                    var d = res.DecisionHistory[i];
                    string col = d.isWarning ? "#fca5a5" : "#e2e8f0";
                    sb.AppendLine($"<div style='color:{col}'>• {WebUtility.HtmlEncode(LocalizationMgr.Pick(d.summaryUz, d.summaryEn))}</div>");
                }
            }

            sb.AppendLine("<div class='stamp'>");
            sb.AppendLine("<div class='stamp-top'>NASA APPROVED</div>");
            sb.AppendLine($"<div class='stamp-bot'>SOL {sol} • VERIFIED</div>");
            sb.AppendLine("</div>");

            sb.AppendLine("</div></div></div></div>"); // end report-card, right-col, cert-grid, cert-frame

            // === DEEP TELEMETRY ANALYTICS DASHBOARD BELOW CERTIFICATE ===
            sb.AppendLine("<div class='dash'>");
            sb.AppendLine("<h2 style='margin-top:0'>Sol-1 to Sol-7 Telemetry Timeline (Black Box Recorder)</h2>");
            sb.AppendLine("<div class='chart-box'>" + svgChart + "</div>");

            sb.AppendLine("<h2>Top-5 Mars Commanders Leaderboard</h2>");
            sb.AppendLine("<table><tr><th>#</th><th>Commander</th><th>Score</th><th>Stars</th><th>Sols</th><th>Science</th><th>Date</th></tr>");
            for (int i = 0; i < lbEntries.Count; i++)
            {
                var e = lbEntries[i];
                sb.AppendLine($"<tr><td>#{i + 1}</td><td><b>{WebUtility.HtmlEncode(e.name)}</b></td><td>{e.score}</td><td style='color:#facc15'>{new string('\u2605', e.stars)}</td><td>{e.sols}/7</td><td>{e.science}%</td><td>{WebUtility.HtmlEncode(e.date)}</td></tr>");
            }
            sb.AppendLine("</table>");
            sb.AppendLine($"<div style='margin-top:16px;font-size:12px;color:#64748b;text-align:center'>Mars Outpost: Sol-7 • Telemetry CSV saved alongside report: {WebUtility.HtmlEncode(csvFileName)}</div>");
            sb.AppendLine("</div>");

            sb.AppendLine("</div></body></html>");
            File.WriteAllText(htmlPath, sb.ToString(), Encoding.UTF8);
        }

        private static string BuildSvgChart(OutpostResourceSystem res, int finalSol)
        {
            var pts = new List<(string lbl, float p, float l, float sh, float sci)>();
            if (res != null && res.BlackBoxTimeline != null)
            {
                for (int i = 0; i < res.BlackBoxTimeline.Count; i++)
                {
                    var b = res.BlackBoxTimeline[i];
                    pts.Add(($"Sol {b.sol}", b.power, b.life, b.shield, b.science));
                }
            }
            if (res != null)
                pts.Add(($"Final (S{finalSol})", res.power, res.lifeSupport, res.shielding, res.scienceGoal));
            if (pts.Count == 1)
                pts.Insert(0, ("Sol 1", pts[0].p, pts[0].l, pts[0].sh, 0f));

            const float w = 860f;
            const float h = 228f;
            const float padL = 46f;
            const float padR = 22f;
            const float padT = 34f; // Leaves clean breathing room for legend above 100%
            const float padB = 34f;
            float plotW = w - padL - padR;
            float plotH = h - padT - padB;

            string Poly(Func<int, float> getter, string color)
            {
                var pSb = new StringBuilder();
                for (int i = 0; i < pts.Count; i++)
                {
                    float x = padL + (pts.Count > 1 ? (i / (float)(pts.Count - 1)) * plotW : plotW * 0.5f);
                    float y = padT + (1f - Mathf.Clamp01(getter(i) / 100f)) * plotH;
                    pSb.Append($"{x:F1},{y:F1} ");
                }
                return $"<polyline fill='none' stroke='{color}' stroke-width='3' points='{pSb.ToString().TrimEnd()}' />";
            }

            var svg = new StringBuilder();
            svg.AppendLine($"<svg viewBox='0 0 {w} {h}' width='100%' height='228'>");
            svg.AppendLine("<text x='46' y='16' fill='#facc15' font-size='12' font-weight='700'>■ Power</text>");
            svg.AppendLine("<text x='128' y='16' fill='#34d399' font-size='12' font-weight='700'>■ Life Support</text>");
            svg.AppendLine("<text x='246' y='16' fill='#38bdf8' font-size='12' font-weight='700'>■ Shield</text>");
            svg.AppendLine("<text x='332' y='16' fill='#c084fc' font-size='12' font-weight='700'>■ Science</text>");

            for (int g = 0; g <= 4; g++)
            {
                float gy = padT + (g / 4f) * plotH;
                int val = 100 - g * 25;
                svg.AppendLine($"<line x1='{padL}' y1='{gy:F1}' x2='{w - padR}' y2='{gy:F1}' stroke='#1e3358' stroke-dasharray='4,4' />");
                svg.AppendLine($"<text x='6' y='{gy + 4:F1}' fill='#64748b' font-size='11'>{val}%</text>");
            }

            svg.AppendLine(Poly(i => pts[i].p, "#facc15"));
            svg.AppendLine(Poly(i => pts[i].l, "#34d399"));
            svg.AppendLine(Poly(i => pts[i].sh, "#38bdf8"));
            svg.AppendLine(Poly(i => pts[i].sci, "#c084fc"));

            for (int i = 0; i < pts.Count; i++)
            {
                float x = padL + (pts.Count > 1 ? (i / (float)(pts.Count - 1)) * plotW : plotW * 0.5f);
                svg.AppendLine($"<text x='{x:F1}' y='{h - 8}' text-anchor='middle' fill='#94a3b8' font-size='11'>{WebUtility.HtmlEncode(pts[i].lbl)}</text>");
            }

            svg.AppendLine("</svg>");
            return svg.ToString();
        }
    }
}
