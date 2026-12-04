using System;
using System.Collections.Generic;
using Mm24f.Core;
using MMXR.Shared;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MMXR.TitleBgm
{
    /// <summary>
    /// 标题画面改成点唱机曲目轮播。
    ///
    /// 原版标题只有一首：Wwise 音乐容器 SND_BGM_MAP\BGM_Title 下只挂了一个音乐段
    /// MMXR_Thema_(Reborn Version)（237897913.wem，2 分 28 秒），循环到进档为止。
    /// 点唱机那 24 张唱片则全是同一个 BGM.bnk 里的事件（Play_BGMxx / Stop_BGMxx），
    /// 所以标题场景里这些事件一样能发——不需要额外加载 bank。
    ///
    /// 玩法：进标题后先掐掉原版主题曲，把曲目洗成一张歌单顺序放，放完一轮再重洗；
    /// 换到下一张歌单时保证开头那首不是上一轮结尾那首，避免同一首连着放两遍。
    /// 单曲什么时候算放完：优先看 Wwise 给的播放位置（事件循环，位置跳回去就是一轮），
    /// 位置读不到就按 TitleBgmTrackSec 的上限切。
    /// </summary>
    internal static class TitleBgm
    {
        internal struct Track
        {
            internal string Play;
            internal string Stop;
            internal string Name;
            /// <summary>
            /// 这首不是点唱机的 Sound 事件，而是标题那套交互音乐：要先 SetSwitch("Maps","Title")
            /// 再发 BGM_Maps。它只在标题的音乐容器里，唱片表里没有。
            /// </summary>
            internal bool MapMusic;
        }

        // 前 24 项与 masterdata 的 record 表一致（点唱机唱片），最后一项是标题音乐容器里的那颗 Reborn 版主题曲
        internal static readonly Track[] Tracks =
        {
            new Track { Play = "Play_BGM01_THEME",     Stop = "Stop_BGM01_THEME",     Name = "滅亡序曲" },
            new Track { Play = "Play_BGM02_CALL",      Stop = "Stop_BGM02_CALL",      Name = "呼喚" },
            new Track { Play = "Play_BGM03_HERO",      Stop = "Stop_BGM03_HERO",      Name = "前往荒野" },
            new Track { Play = "Play_BGM04_HEROINE",   Stop = "Stop_BGM04_HEROINE",   Name = "純真" },
            new Track { Play = "Play_BGM05_KANATA",    Stop = "Stop_BGM05_KANATA",    Name = "遠方" },
            new Track { Play = "Play_BGM06_BTL",       Stop = "Stop_BGM06_BTL",       Name = "戰鬥" },
            new Track { Play = "Play_BGM07_BIGBTL",    Stop = "Stop_BGM07_BIGBTL",    Name = "激戰" },
            new Track { Play = "Play_BGM08_SYUKUTEKI", Stop = "Stop_BGM08_SYUKUTEKI", Name = "宿敵" },
            new Track { Play = "Play_BGM09_HAGANE",    Stop = "Stop_BGM09_HAGANE",    Name = "鋼鐵咆哮" },
            new Track { Play = "Play_BGM10_WANTED",    Stop = "Stop_BGM10_WANTED",    Name = "WANTED!" },
            new Track { Play = "Play_BGM12_LASTBTL",   Stop = "Stop_BGM12_LASTBTL",   Name = "聖戰" },
            new Track { Play = "Play_BGM13_ZENMETSU",  Stop = "Stop_BGM13_ZENMETSU",  Name = "滅亡" },
            new Track { Play = "Play_BGM15_FLD1",      Stop = "Stop_BGM15_FLD1",      Name = "殷切期望者" },
            new Track { Play = "Play_BGM16_FLD2",      Stop = "Stop_BGM16_FLD2",      Name = "無路之道" },
            new Track { Play = "Play_BGM17_FLD3",      Stop = "Stop_BGM17_FLD3",      Name = "復仇" },
            new Track { Play = "Play_BGM18_DNG1",      Stop = "Stop_BGM18_DNG1",      Name = "廢墟的回響" },
            new Track { Play = "Play_BGM19_DNG2",      Stop = "Stop_BGM19_DNG2",      Name = "虎穴" },
            new Track { Play = "Play_BGM20_DNG3",      Stop = "Stop_BGM20_DNG3",      Name = "未知" },
            new Track { Play = "Play_BGM21_DNG4",      Stop = "Stop_BGM21_DNG4",      Name = "廢棄工廠" },
            new Track { Play = "Play_BGM22_IB1",       Stop = "Stop_BGM22_IB1",       Name = "鋼鐵祠堂" },
            new Track { Play = "Play_BGM23_IB2",       Stop = "Stop_BGM23_IB2",       Name = "一個屋簷下" },
            new Track { Play = "Play_BGM24_BAR",       Stop = "Stop_BGM24_BAR",       Name = "坦克伏特加" },
            new Track { Play = "Play_BGM25_KIKI",      Stop = "Stop_BGM25_KIKI",      Name = "危機" },
            new Track { Play = "Play_BGM26_LOVE",      Stop = "Stop_BGM26_LOVE",      Name = "愛的主題曲" },
            new Track { Play = "BGM_Maps",             Stop = "BGM_Maps_Stop",        Name = "MMXR_Thema（Reborn 版主题曲）", MapMusic = true }
        };

        /// <summary>标题曲固定排在最后一位，第一张歌单把它压到尾部，之后就跟着一起洗。</summary>
        private const int TitleTrack = 24;

        private const string TitleScene = "Title";
        // AK_EnableGetSourcePlayPosition：允许对这个 playingId 读播放位置
        private const uint PlayPosFlag = 1048576u;

        private static readonly List<int> Queue = new List<int>();
        private static readonly HashSet<string> SeenEvents = new HashSet<string>();

        private static bool _inTitle;
        private static float _enterAt;
        private static int _current = -1;
        private static int _lastPlayed = -1;
        private static uint _playing;
        private static int _pos;
        private static float _started;
        private static float _logAt;
        private static bool _freshDeck = true;
        private static System.Random _rng = new System.Random();

        internal static bool On
        {
            get { return MxTuning.Get("TitleBgm", 1f) >= 0.5f; }
        }

        internal static void Poll()
        {
            bool inTitle = SceneManager.GetActiveScene().name == TitleScene;
            if (inTitle != _inTitle)
            {
                _inTitle = inTitle;
                if (inTitle)
                {
                    _enterAt = Time.unscaledTime + 2f;
                    _current = -1;
                    Queue.Clear();
                    // 原版标题曲是音乐容器那条（BGM_Maps + Maps=Title），另外 46 首 Sound 事件也一起清一遍，
                    // 免得从档里退回标题时上一首还在响
                    Post("BGM_Maps_Stop");
                    Post("Stop_BGM01_THEME");
                    MxLog.I("标题曲：进入标题，接管原版主题曲");
                }
                else
                {
                    StopCurrent();
                }
            }

            if (!_inTitle || !On)
            {
                if (!On && _current >= 0)
                {
                    StopCurrent();
                }
                return;
            }

            if (Time.unscaledTime < _enterAt)
            {
                return;
            }

            if (_current < 0)
            {
                Next();
                return;
            }

            int pos;
            bool hasPos = AkSoundEngine.GetSourcePlayPosition(_playing, out pos) == AKRESULT.AK_Success && pos >= 0;
            if (hasPos)
            {
                if (Time.unscaledTime >= _logAt)
                {
                    _logAt = Time.unscaledTime + 3f;
                    MxLog.D("标题曲：播放位置 " + pos + "ms");
                }
                // 事件是循环的：位置跳回到开头，说明这一轮已经放完了
                if (pos + 300 < _pos)
                {
                    Next();
                    return;
                }
                _pos = pos;
            }
            else if (Time.unscaledTime >= _logAt)
            {
                // 位置读不到（音乐容器常见）：退化成看这个 gameObject 上到底有没有在播的源
                _logAt = Time.unscaledTime + 5f;
                uint n = 8u;
                uint[] ids = new uint[8];
                AKRESULT r = AkSoundEngine.GetPlayingIDsFromGameObject(Cam(), ref n, ids);
                MxLog.D("标题曲：playing=" + n + " result=" + r + " 我们的=" + _playing);
            }

            float limit = MxTuning.Get("TitleBgmTrackSec", 180f);
            if (limit > 5f && Time.unscaledTime - _started > limit)
            {
                Next();
            }
        }

        private static void Next()
        {
            StopCurrent();
            if (Queue.Count == 0)
            {
                Refill();
            }
            _current = Queue[0];
            Queue.RemoveAt(0);
            Track t = Tracks[_current];
            if (t.MapMusic)
            {
                // 标题那套交互音乐要先选到 Maps=Title 这个 switch，再发 BGM_Maps
                AKRESULT sw = AkSoundEngine.SetSwitch("Maps", "Title", Cam());
                _playing = AkSoundEngine.PostEvent(t.Play, Cam(), PlayPosFlag, null, null);
                MxLog.I("标题曲：SetSwitch(Maps,Title)=" + sw);
            }
            else
            {
                _playing = AkSoundEngine.PostEvent(t.Play, Cam(), PlayPosFlag, null, null);
            }
            _pos = 0;
            _started = Time.unscaledTime;
            _lastPlayed = _current;
            MxLog.I("标题曲：第 " + (_current + 1) + "/" + Tracks.Length + " 首 " + t.Name
                + "（剩余歌单 " + Queue.Count + "，playingId=" + _playing + "）");
        }

        private static void StopCurrent()
        {
            if (_current < 0)
            {
                return;
            }
            // 先按 playingId 精确停：离开标题时游戏可能已经开始放新场景的曲子，发 Stop 事件有误伤风险
            if (_playing != 0u)
            {
                try
                {
                    AkSoundEngine.ExecuteActionOnPlayingID(
                        AkActionOnEventType.AkActionOnEventType_Stop, _playing, 500);
                }
                catch (Exception)
                {
                }
            }
            Post(Tracks[_current].Stop);
            _current = -1;
            _playing = 0u;
        }

        /// <summary>洗一张新歌单。整张歌单放完后才重洗，且开头避开上一首。</summary>
        private static void Refill()
        {
            List<int> idx = new List<int>(Tracks.Length);
            for (int i = 0; i < Tracks.Length; i++)
            {
                idx.Add(i);
            }
            for (int i = idx.Count - 1; i > 0; i--)
            {
                int j = _rng.Next(i + 1);
                int tmp = idx[i];
                idx[i] = idx[j];
                idx[j] = tmp;
            }
            // 刚加入歌单的主题曲：第一张歌单先排在最后，之后就跟其它曲子一起洗
            if (_freshDeck)
            {
                idx.Remove(TitleTrack);
                idx.Add(TitleTrack);
                _freshDeck = false;
            }
            if (idx.Count > 1 && idx[0] == _lastPlayed)
            {
                int tmp = idx[0];
                idx[0] = idx[1];
                idx[1] = tmp;
            }
            Queue.AddRange(idx);
            MxLog.I("标题曲：歌单重洗，共 " + idx.Count + " 首");
        }

        private static void Post(string evt)
        {
            try
            {
                AkSoundEngine.PostEvent(evt, Cam());
            }
            catch (Exception e)
            {
                MxLog.I("标题曲：发 " + evt + " 失败 " + e.GetType().Name);
            }
        }

        private static GameObject Cam()
        {
            CamController cc = Singleton<CamController>.Instance;
            if (cc == null || cc.Camera == null)
            {
                return null;
            }
            return cc.Camera.gameObject;
        }

        /// <summary>标题场景里把游戏自己发的事件名记下来，用来确认原版标题曲是哪一个事件。</summary>
        internal static void NoteEvent(string evt)
        {
            if (string.IsNullOrEmpty(evt) || !_inTitle || SeenEvents.Count >= 24)
            {
                return;
            }
            if (SeenEvents.Add(evt))
            {
                MxLog.I("标题曲：场景事件 " + evt);
            }
        }
    }
}
