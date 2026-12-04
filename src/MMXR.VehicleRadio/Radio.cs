using System;
using System.Collections.Generic;
using Mm24f.Battle;
using Mm24f.Character;
using Mm24f.Core;
using MMXR.Shared;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MMXR.VehicleRadio
{
    /// <summary>
    /// 战车电台：坐在车里的时候，用点唱机那套曲子顶掉地图 BGM。
    ///
    /// 原版地图音乐只有一个事件 BGM_Maps，曲子由 Wwise switch group "Maps" 决定，
    /// 值靠场景里的 WwiseSetSwitchArea 进出区域时设（城镇一套、野外一套……），
    /// 每张图固定，玩家没法换。这里在乘车期间把它停掉，改放点唱机的 Play_BGMxx，
    /// 下车再把 BGM_Maps 发回去，让原版按当前 switch 继续。
    ///
    /// 让位的时机：战斗（BattleManager.IsInWar）、场景切换、不在车里。这几种情况下
    /// 立刻停电台，避免和战斗曲/新场景曲叠在一起。
    /// </summary>
    internal static class Radio
    {
        internal struct Track
        {
            internal string Play;
            internal string Stop;
            internal string Name;
            internal float Sec;
        }

        /// <summary>点唱机 24 张唱片，顺序与标题轮播一致，时长取音源实测值。</summary>
        internal static readonly Track[] Tracks =
        {
            new Track { Play = "Play_BGM01_THEME",     Stop = "Stop_BGM01_THEME",     Name = "滅亡序曲", Sec = 186.5f },
            new Track { Play = "Play_BGM02_CALL",      Stop = "Stop_BGM02_CALL",      Name = "呼喚", Sec = 118.0f },
            new Track { Play = "Play_BGM03_HERO",      Stop = "Stop_BGM03_HERO",      Name = "前往荒野", Sec = 282.0f },
            new Track { Play = "Play_BGM04_HEROINE",   Stop = "Stop_BGM04_HEROINE",   Name = "純真", Sec = 106.5f },
            new Track { Play = "Play_BGM05_KANATA",    Stop = "Stop_BGM05_KANATA",    Name = "遠方", Sec = 143.8f },
            new Track { Play = "Play_BGM06_BTL",       Stop = "Stop_BGM06_BTL",       Name = "戰鬥", Sec = 97.6f },
            new Track { Play = "Play_BGM07_BIGBTL",    Stop = "Stop_BGM07_BIGBTL",    Name = "激戰", Sec = 73.9f },
            new Track { Play = "Play_BGM08_SYUKUTEKI", Stop = "Stop_BGM08_SYUKUTEKI", Name = "宿敵", Sec = 178.2f },
            new Track { Play = "Play_BGM09_HAGANE",    Stop = "Stop_BGM09_HAGANE",    Name = "鋼鐵咆哮", Sec = 147.9f },
            new Track { Play = "Play_BGM10_WANTED",    Stop = "Stop_BGM10_WANTED",    Name = "WANTED!", Sec = 214.1f },
            new Track { Play = "Play_BGM12_LASTBTL",   Stop = "Stop_BGM12_LASTBTL",   Name = "聖戰", Sec = 352.9f },
            new Track { Play = "Play_BGM13_ZENMETSU",  Stop = "Stop_BGM13_ZENMETSU",  Name = "滅亡", Sec = 64.0f },
            new Track { Play = "Play_BGM15_FLD1",      Stop = "Stop_BGM15_FLD1",      Name = "殷切期望者", Sec = 285.0f },
            new Track { Play = "Play_BGM16_FLD2",      Stop = "Stop_BGM16_FLD2",      Name = "無路之道", Sec = 257.8f },
            new Track { Play = "Play_BGM17_FLD3",      Stop = "Stop_BGM17_FLD3",      Name = "復仇", Sec = 260.5f },
            new Track { Play = "Play_BGM18_DNG1",      Stop = "Stop_BGM18_DNG1",      Name = "廢墟的回響", Sec = 230.5f },
            new Track { Play = "Play_BGM19_DNG2",      Stop = "Stop_BGM19_DNG2",      Name = "虎穴", Sec = 80.1f },
            new Track { Play = "Play_BGM20_DNG3",      Stop = "Stop_BGM20_DNG3",      Name = "未知", Sec = 215.1f },
            new Track { Play = "Play_BGM21_DNG4",      Stop = "Stop_BGM21_DNG4",      Name = "廢棄工廠", Sec = 194.3f },
            new Track { Play = "Play_BGM22_IB1",       Stop = "Stop_BGM22_IB1",       Name = "鋼鐵祠堂", Sec = 157.6f },
            new Track { Play = "Play_BGM23_IB2",       Stop = "Stop_BGM23_IB2",       Name = "一個屋簷下", Sec = 164.0f },
            new Track { Play = "Play_BGM24_BAR",       Stop = "Stop_BGM24_BAR",       Name = "坦克伏特加", Sec = 81.7f },
            new Track { Play = "Play_BGM25_KIKI",      Stop = "Stop_BGM25_KIKI",      Name = "危機", Sec = 73.3f },
            new Track { Play = "Play_BGM26_LOVE",      Stop = "Stop_BGM26_LOVE",      Name = "愛的主題曲", Sec = 123.8f }
        };

        private const string MapEvent = "BGM_Maps";
        private const string TitleScene = "Title";
        private const string MapStop = "BGM_Maps_Stop";
        private const uint PlayPosFlag = 1048576u;

        private static int _index = -1;
        private static uint _playing;
        private static float _started;
        private static float _nextPoll;
        private static float _offSince;
        private static bool _on;
        private static bool _wasInCar;
        private static int _logLeft = 12;

        /// <summary>给 HUD 那行用；没在放的时候返回 null。</summary>
        internal static string NowPlaying
        {
            get
            {
                if (!_on || _index < 0 || _index >= Tracks.Length)
                {
                    return null;
                }
                return "电台 · " + Tracks[_index].Name;
            }
        }

        /// <summary>0.3 秒查一次玩家在哪，没必要每帧问 GameManager。</summary>
        internal static void Tick()
        {
            if (Time.unscaledTime < _nextPoll)
            {
                return;
            }
            _nextPoll = Time.unscaledTime + 0.3f;

            bool want;
            try
            {
                want = MxTuning.Get("VehicleRadio", 1f) >= 0.5f && WantsMusic();
            }
            catch (Exception)
            {
                return;
            }

            if (want)
            {
                _offSince = 0f;
                if (!_on)
                {
                    Begin();
                }
            }
            else if (_on)
            {
                // 迟滞：进档、换图那一瞬间条件会短暂不成立，等 3 秒还不行才真的交还，
                // 否则地图曲刚发回去又被抢过来，当前这首每次都从头放。
                if (_offSince <= 0f)
                {
                    _offSince = Time.unscaledTime;
                }
                if (Time.unscaledTime - _offSince > 3f)
                {
                    _offSince = 0f;
                    End();
                }
            }

            if (!_on)
            {
                return;
            }

            float limit = Tracks[_index].Sec;
            if (limit <= 1f)
            {
                limit = MxTuning.Get("VehicleRadioTrackSec", 180f);
            }
            float scale = MxTuning.Get("VehicleRadioSecScale", 1f);
            if (scale <= 0f)
            {
                scale = 1f;
            }
            if (Time.unscaledTime - _started > limit * scale)
            {
                MxLog.D("战车电台：到时长自动切 " + (Time.unscaledTime - _started).ToString("0.0")
                    + " / " + (limit * scale).ToString("0.0"));
                NextTrack();
            }
        }

        /// <summary>手动切下一首；电台没在播时先开起来。</summary>
        internal static void NextTrack()
        {
            if (!_on)
            {
                Begin();
                return;
            }
            MxLog.D("战车电台：上一首播了 " + (Time.unscaledTime - _started).ToString("0.0") + " 秒");
            StopCurrent();
            _index = (_index + 1) % Tracks.Length;
            Post();
        }

        /// <summary>F 键的总开关：只在开车时有用，下车自动停。</summary>
        internal static void Toggle()
        {
            float cur = MxTuning.Get("VehicleRadio", 1f);
            bool next = cur < 0.5f;
            MxTuning.SetOverride("VehicleRadio", next ? 1f : 0f);
            MxLog.I("战车电台：" + (next ? "开" : "关"));
            if (!next && _on)
            {
                End();
            }
            else if (next)
            {
                Tick();
            }
        }

        /// <summary>开车、不在战斗、不在读图——三个条件都满足才放。</summary>
        private static bool WantsMusic()
        {
            GameManager gm = Singleton<GameManager>.Instance;
            if (gm == null)
            {
                return false;
            }
            if (BattleManager.IsInWar)
            {
                return false;
            }
            // 标题场景里 GetPlayerBrain 也会给到转台那台车，必须挡掉，否则和标题轮播撞车
            if (SceneManager.GetActiveScene().name == TitleScene)
            {
                return false;
            }
            CharacterBrainBase brain = gm.GetPlayerBrain(nullable: true);
            VehicleBrain vb = brain as VehicleBrain;
            if (vb == null)
            {
                return false;
            }
            // 标题转台那台车也能被 GetPlayerBrain 拿到，只有队伍里的车才算数
            VehicleEntity ve = vb.GetEntity();
            if (ve == null)
            {
                return false;
            }
            bool mine = false;
            foreach (HumanEntity m in gm.GetAllPartyMembers(includeDog: true))
            {
                if (m != null && m.GetVehicle() == ve)
                {
                    mine = true;
                    break;
                }
            }
            if (!mine)
            {
                return false;
            }
            return Cam() != null;
        }

        private static void Begin()
        {
            if (Tracks.Length == 0)
            {
                return;
            }
            // 先掐地图曲：BGM_Maps 是交互音乐容器，Stop 之后 switch 变了也不会自己回来
            PostRaw(MapStop);
            if (_index < 0)
            {
                _index = 0;
            }
            _on = true;
            Post();
            MxLog.I("战车电台：开始接管地图 BGM（第 " + (_index + 1) + "/" + Tracks.Length
                + " 首 " + Tracks[_index].Name + "）");
        }

        private static void End()
        {
            if (!_on)
            {
                return;
            }
            StopCurrent();
            _on = false;
            // 下车/进战斗：把原版地图曲发回去，让它按当前 Maps switch 重新起
            PostRaw(MapStop);
            PostRaw(MapEvent);
            MxLog.I("战车电台：交还地图 BGM");
        }

        private static void Post()
        {
            Track t = Tracks[_index];
            _playing = AkSoundEngine.PostEvent(t.Play, Cam(), PlayPosFlag, null, null);
            _started = Time.unscaledTime;
            if (_logLeft > 0)
            {
                _logLeft--;
                MxLog.I("战车电台：第 " + (_index + 1) + "/" + Tracks.Length + " 首 " + t.Name
                    + "（" + t.Sec.ToString("0") + " 秒，playingId=" + _playing + "）");
            }
        }

        private static void StopCurrent()
        {
            if (_playing != 0u)
            {
                try
                {
                    AkSoundEngine.ExecuteActionOnPlayingID(
                        AkActionOnEventType.AkActionOnEventType_Stop, _playing, 300);
                }
                catch (Exception)
                {
                }
            }
            if (_index >= 0 && _index < Tracks.Length)
            {
                PostRaw(Tracks[_index].Stop);
            }
            _playing = 0u;
        }

        private static void PostRaw(string evt)
        {
            GameObject go = Cam();
            if (go == null)
            {
                return;
            }
            try
            {
                AkSoundEngine.PostEvent(evt, go);
            }
            catch (Exception e)
            {
                MxLog.I("战车电台：发 " + evt + " 失败 " + e.GetType().Name);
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

        /// <summary>拍照模式之类的界面会把主相机切走，这时候别动 BGM。</summary>
        internal static void Reset()
        {
            if (_on)
            {
                End();
            }
            _index = -1;
        }
    }
}
