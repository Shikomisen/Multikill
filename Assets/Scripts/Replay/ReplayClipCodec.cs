// ReplayClipCodec — packs a ReplayClip to a compact byte[] and back, so the server can
// stream the finished highlight to every client (in small chunks) at round end. This is
// the dev guide's rule in practice: replicate the recorded *data* once, then each client
// renders its own visuals from it — no per-frame network traffic.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public static class ReplayClipCodec
{
    public static byte[] Serialize(ReplayClip clip)
    {
        using (MemoryStream ms = new MemoryStream())
        using (BinaryWriter w = new BinaryWriter(ms))
        {
            w.Write(clip.ownerId);
            w.Write(clip.ownerName ?? "");
            w.Write(clip.streak);
            w.Write(clip.duration);

            w.Write(clip.killShots != null ? clip.killShots.Count : 0);
            if (clip.killShots != null)
                foreach (ReplayKillShot ks in clip.killShots)
                {
                    w.Write(ks.t);
                    w.Write(ks.from.x); w.Write(ks.from.y); w.Write(ks.from.z);
                    w.Write(ks.to.x); w.Write(ks.to.y); w.Write(ks.to.z);
                    w.Write(ks.headshot);
                }

            w.Write(clip.names != null ? clip.names.Count : 0);
            if (clip.names != null)
                foreach (KeyValuePair<int, string> kv in clip.names)
                {
                    w.Write(kv.Key);
                    w.Write(kv.Value ?? "?");
                }

            w.Write(clip.frames.Count);
            foreach (ReplayFrame f in clip.frames)
            {
                w.Write(f.t);
                w.Write(f.samples.Count);
                foreach (ReplaySample s in f.samples)
                {
                    w.Write(s.id);
                    w.Write(s.pos.x); w.Write(s.pos.y); w.Write(s.pos.z);
                    w.Write(s.yaw);
                    w.Write(s.pitch);
                }
            }
            w.Flush();
            return ms.ToArray();
        }
    }

    public static ReplayClip Deserialize(byte[] data)
    {
        using (MemoryStream ms = new MemoryStream(data))
        using (BinaryReader r = new BinaryReader(ms))
        {
            ReplayClip clip = new ReplayClip();
            clip.ownerId = r.ReadInt32();
            clip.ownerName = r.ReadString();
            clip.streak = r.ReadInt32();
            clip.duration = r.ReadSingle();

            int killCount = r.ReadInt32();
            clip.killShots = new List<ReplayKillShot>(killCount);
            clip.killTimes = new List<float>(killCount);
            for (int i = 0; i < killCount; i++)
            {
                ReplayKillShot ks = new ReplayKillShot { t = r.ReadSingle() };
                ks.from = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                ks.to = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                ks.headshot = r.ReadBoolean();
                clip.killShots.Add(ks);
                clip.killTimes.Add(ks.t);
            }

            int nameCount = r.ReadInt32();
            clip.names = new Dictionary<int, string>(nameCount);
            for (int i = 0; i < nameCount; i++)
            {
                int id = r.ReadInt32();
                clip.names[id] = r.ReadString();
            }

            int frameCount = r.ReadInt32();
            clip.frames = new List<ReplayFrame>(frameCount);
            for (int i = 0; i < frameCount; i++)
            {
                ReplayFrame f = new ReplayFrame { t = r.ReadSingle() };
                int sampleCount = r.ReadInt32();
                for (int j = 0; j < sampleCount; j++)
                {
                    ReplaySample s = new ReplaySample { id = r.ReadInt32() };
                    s.pos = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                    s.yaw = r.ReadSingle();
                    s.pitch = r.ReadSingle();
                    f.samples.Add(s);
                }
                clip.frames.Add(f);
            }
            return clip;
        }
    }
}
