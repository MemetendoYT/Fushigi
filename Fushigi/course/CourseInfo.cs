using Fasterflect;
using Fushigi.Byml;
using Fushigi.Byml.Serializer;
using Fushigi.rstb;
using Fushigi.SARC;
using Fushigi.util;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Fushigi.course
{
    [Serializable]
    public class CourseInfo : BymlObject
    {
        [BymlIgnore]
        public bool hasEditedLevelName = false;

        [BymlProperty("CourseDifficulty")]
        public object CourseDifficulty { get; set; }
        public object CourseKind { get; set; }
        public object CoursePlayerMorphType { get; set; }
        public string CourseNameLabel { get; set; }
        public string CourseScreenCaptureMainActor { get; set; }
        public string CourseStartXLinkKey { get; set; }
        public string CourseThumbnailPath { get; set; }
        public int CourseTimer { get; set; }
        public object CourseTimerType { get; set; }
        public object DemoCourseKind { get; set; }
        public object GiveBadgeIdOnCourseClear { get; set; }
        public int GlobalCourseId { get; set; }
        public bool IsCourseTimerAutoStart { get; set; }
        public bool IsDashMiniCourse { get; set; }
        public bool IsExistWonderQuiz { get; set; }
        public bool IsInvisibleBadgeSetShadow { get; set; }
        public bool IsUseTheEndUI { get; set; }
        public object NeedBadgeIdEnterCourse { get; set; }
        public bool NoNeedRetrySuggestBadge { get; set; }
        public object RaceCourseType { get; set; }
        public List<object> SuggestBadgeList { get; set; }
        public string SuggestBadgeReplaceLabel { get; set; }
        public List<object> TipsTags { get; set; }
        public List<TipInfo> TipsInfo { get; set; }
        public object UnlockBadgeIdOnCourseClear { get; set; }


        public CourseInfo(string name, bool isWorldMap)
        {
            if (isWorldMap)
                return;

            var courseFilePath = "";
            Byml.Byml byml;
            var test = "";
            if (Ounce.isOunce)
            {
                courseFilePath = $"Stage/CourseInfo/{name}.game__stage__CourseInfo.bgyml";
                byml = new Byml.Byml(new MemoryStream(RomFS.GetOrLoadBootUpPack().OpenFile(courseFilePath)));
            }
            else
            {
                courseFilePath = FileUtil.FindContentPath(Path.Combine("Stage", "CourseInfo", $"{name}.game__stage__CourseInfo.bgyml"));
                byml = new Byml.Byml(new MemoryStream(File.ReadAllBytes(courseFilePath)));
            }

            this.Load((BymlHashTable)byml.Root);
        }

        public void Save(RSTB resource_table, string folder, string courseName)
        {
            if (!Directory.Exists(folder))
                Directory.CreateDirectory(folder);

            var root = this.Serialize();

            var byml = new Byml.Byml(root);
            var mem = new MemoryStream();
            byml.Save(mem);

            var decomp_size = (uint)mem.Length;

            //Compress and save the course area           
            string levelPath = Path.Combine(folder, $"{courseName}.game__stage__CourseInfo.bgyml");

            if (Ounce.isOunce)
            {
                string fileName = $"Stage/CourseInfo/{courseName}.game__stage__CourseInfo.bgyml";
                string packPath = Path.Combine(UserSettings.GetModRomFSPath(), "Pack/Bootup.Nin_Ounce_NVN2.pack.zs");

                SARC.SARC pack = RomFS.GetOrLoadBootUpPack();
                pack.SetFile(fileName, mem.ToArray());
                FileUtil.SaveSarc(pack, packPath);
            }
            else
            {
                File.WriteAllBytes(levelPath, mem.ToArray());
            }

            //Update resource table
            // filePath is a key not an actual path so we cannot use Path.Combine
            resource_table.SetResource($"Stage/CourseInfo/{courseName}.game__stage__CourseInfo.bgyml", decomp_size);
        }

        [Serializable]
        public class TipInfo
        {
            public object Cond { get; set; } 
            public string Label { get; set; }
        }
    }
}
