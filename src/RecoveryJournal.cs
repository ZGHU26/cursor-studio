using System;
using System.IO;
using System.Xml.Serialization;

namespace MouseStudioV2
{
    public sealed class RecoverySnapshot
    {
        public int Version = 1;
        public uint MouseTrails;
        public string Session;
    }

    static class RecoveryJournal
    {
        public static string FilePath { get { return Path.Combine(Storage.Data, "恢复快照.xml"); } }

        public static void Write(uint trails, string session)
        {
            Directory.CreateDirectory(Storage.Data);
            string temporary = FilePath + ".tmp";
            using (FileStream stream = File.Create(temporary))
            {
                new XmlSerializer(typeof(RecoverySnapshot)).Serialize(stream,
                    new RecoverySnapshot { MouseTrails = trails, Session = session });
                stream.Flush(true);
            }
            if (File.Exists(FilePath)) File.Replace(temporary, FilePath, null);
            else File.Move(temporary, FilePath);
        }

        public static RecoverySnapshot Read()
        {
            if (!File.Exists(FilePath)) return null;
            using (FileStream stream = File.OpenRead(FilePath))
            {
                RecoverySnapshot snapshot = (RecoverySnapshot)new XmlSerializer(typeof(RecoverySnapshot)).Deserialize(stream);
                if (snapshot.Version != 1 || snapshot.MouseTrails > 100) throw new InvalidDataException("恢复快照无效，请检查原系统鼠标轨迹设置。");
                return snapshot;
            }
        }

        public static void Clear(string session)
        {
            RecoverySnapshot snapshot = Read();
            if (snapshot != null && snapshot.Session == session) File.Delete(FilePath);
        }

        public static void RestoreSavedScheme()
        {
            RecoverySnapshot snapshot = Read();
            Native.Reset();
            if (snapshot != null)
            {
                Native.Trails(snapshot.MouseTrails);
                Clear(snapshot.Session);
            }
            // Without a journal, restoring a cursor scheme never changes mouse trails.
        }
    }
}
