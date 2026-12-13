using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Bubba.Gorilla
{
    /// Tag team: each side picks two fighters. One fights while the partner rests outside the
    /// ring and slowly gets some health back. TAG (P, or the TAG button) swaps them. When a
    /// fighter is knocked out the partner jumps in, and a side loses when both are out.
    /// The tag team ladder is in GorillaArenaLadder (TagLadderFor).
    public partial class GorillaArena
    {
        [Tooltip("Tag team: two fighters a side, tag in and out.")]
        public bool tagMode;
        [Tooltip("Tag team: seconds between tags.")]
        public float tagCooldown = 3f;
        [Tooltip("Tag team: health a resting partner gets back each second, as a share of its full health.")]
        public float restHealPerSecond = 0.02f;
        [Tooltip("Tag team: a resting partner can win back at most this share of its full health over what it had when it tagged out.")]
        public float restHealMax = 0.3f;

        private int playerPartner = 1;
        private int rivalPartner = 3;
        /// The partner resting outside the ring (null when it's not a tag team fight).
        private GorillaFighter playerMate, rivalMate;
        private readonly float[] tagReadyAt = new float[2];
        private readonly float[] downSince = { -1f, -1f };
        private readonly Dictionary<GorillaFighter, Renderer[]> benchShown = new Dictionary<GorillaFighter, Renderer[]>();
        private readonly Dictionary<GorillaFighter, float> benchHealth = new Dictionary<GorillaFighter, float>();
        private float rivalTagThinkAt;
        /// P pressed while a tag can't happen yet (mid-move, knocked down...): it still happens if it can within a moment.
        private float tagWantedUntil;

        private bool TagFight => tagMode && playerMate != null && rivalMate != null;

        /// Every fighter in this fight: the two in the ring and, in tag team, the two resting.
        private GorillaFighter[] AllFighters => new[] { player, rival, playerMate, rivalMate }.Where(f => f != null).ToArray();

        /// A side is beaten when its fighter is out and there is no partner left to jump in.
        private bool PlayerBeaten => player != null && player.IsKO && (playerMate == null || playerMate.IsKO);
        private bool RivalBeaten => rival != null && rival.IsKO && (rivalMate == null || rivalMate.IsKO);
        private bool FightOver => PlayerBeaten || RivalBeaten;

        private int RosterIndex(GorillaFighter f) => f == null ? -1 : System.Array.FindIndex(roster, d => d.fighterId == f.fighterId);
        private FighterDef PartnerDef => roster[Mathf.Clamp(playerPartner, 0, roster.Length - 1)];

        /// The two of your team, lead first (just your fighter outside tag team).
        private int[] PlayerTeam => tagMode ? new[] { playerPick, playerPartner } : new[] { playerPick };

        private string TeamName(int[] team) => string.Join(" & ", team.Select(i => roster[i].displayName));

        /// Builds the two resting partners for a tag team fight (called by StartFight).
        private void BuildPartners()
        {
            playerMate = rivalMate = null;
            if (!tagMode || roster.Length < 2) return;
            playerPartner = FixPartner(playerPick, playerPartner);
            rivalPartner = FixPartner(rivalPick, rivalPartner);
            var mine = new[] { playerPick, playerPartner };
            playerMate = BuildGorilla(roster[playerPartner], "You (partner)", PlayerStart, Color.white);
            rivalMate = BuildGorilla(roster[rivalPartner], "Rival (partner)", RivalStart, mine.Contains(rivalPartner) ? rivalTint : Color.white);
            if (playerMate == null || rivalMate == null)
            {
                foreach (var f in new[] { playerMate, rivalMate }) if (f != null) Destroy(f.gameObject);
                playerMate = rivalMate = null;
                return;
            }
            playerMate.opponent = rival;
            rivalMate.opponent = player;
            tagReadyAt[0] = tagReadyAt[1] = Time.time + 2f;
            downSince[0] = downSince[1] = -1f;
            rivalTagThinkAt = 0f;
        }

        /// Puts the partners outside the ring once everything is hooked up.
        private void BenchPartners()
        {
            benchShown.Clear();
            benchHealth.Clear();
            if (playerMate != null) Bench(playerMate, -1f);
            if (rivalMate != null) Bench(rivalMate, 1f);
        }

        /// A partner can't be the same fighter as the lead.
        private int FixPartner(int lead, int partner)
        {
            if (partner >= 0 && partner < roster.Length && partner != lead) return partner;
            return FirstPartner(lead);
        }

        /// The first fighter after the lead that you own, so the game never picks a locked partner for you.
        private int FirstPartner(int lead)
        {
            for (int k = 1; k < roster.Length; k++)
            {
                int i = (lead + k) % roster.Length;
                if (Session == null || Session.Unlocked(roster[i].fighterId)) return i;
            }
            return (lead + 1) % roster.Length;
        }

        /// Out of the ring: hidden and parked far away, where nothing touches it.
        private void Bench(GorillaFighter f, float side)
        {
            var shown = f.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToArray();
            foreach (var r in shown) r.enabled = false;
            benchShown[f] = shown;
            benchHealth[f] = f.Health;
            f.transform.position = new Vector3(side * 400f, 0f, 0f);
        }

        /// Back into the ring at "at".
        private void Unbench(GorillaFighter f, Vector3 at)
        {
            if (benchShown.TryGetValue(f, out var shown))
                foreach (var r in shown) if (r != null) r.enabled = true;
            benchShown.Remove(f);
            benchHealth.Remove(f);
            f.NewPlace();
            f.transform.position = new Vector3(at.x, 0f, at.z);
            f.FaceOpponentNow();
        }

        /// The fighter in the ring can tag out right now (not in the middle of a move, a grab or a special).
        private bool CanTag(bool playerSide)
        {
            if (!TagFight || FightOver || slowMo != null || superWho != null) return false;
            var me = playerSide ? player : rival;
            var mate = playerSide ? playerMate : rivalMate;
            var foe = playerSide ? rival : player;
            if (me == null || mate == null || foe == null || mate.IsKO) return false;
            if (Time.time < tagReadyAt[playerSide ? 0 : 1]) return false;
            if (me.Busy || me.IsGrappling || me.IsJumping || me.InSpecial || me.OnGlobe || me.IsOnCar) return false;
            if (foe.InSpecial || foe.IsGrappling || foe.heldBy != null || foe.OnGlobe || foe.IsKO) return false;
            return true;
        }

        /// Swaps the fighter in the ring for the partner. forced: the one in the ring was knocked out.
        private void TagIn(bool playerSide, bool forced)
        {
            var outF = playerSide ? player : rival;
            var inF = playerSide ? playerMate : rivalMate;
            var foe = playerSide ? rival : player;
            var foeMate = playerSide ? rivalMate : playerMate;
            if (outF == null || inF == null || foe == null) return;

            // The partner comes in where the other one stood, a step back if that's right on top of the other side.
            Vector3 at = outF.transform.position;
            at.x = Mathf.Clamp(at.x, -ringHalfWidth + 0.8f, ringHalfWidth - 0.8f);
            if (flat)
            {
                float away = Mathf.Sign(at.x - foe.transform.position.x);
                if (away == 0f) away = playerSide ? -1f : 1f;
                float gap = Mathf.Abs(at.x - foe.transform.position.x), need = (inF.Radius + foe.Radius) * 2.2f;
                if (gap < need) at.x = Mathf.Clamp(foe.transform.position.x + away * need, -ringHalfWidth + 0.5f, ringHalfWidth - 0.5f);
            }

            Bench(outF, playerSide ? -1f : 1f);
            if (playerSide) { player = inF; playerMate = outF; }
            else { rival = inF; rivalMate = outF; }
            inF.opponent = foe;
            outF.opponent = foe;
            foe.opponent = inF;
            if (foeMate != null) foeMate.opponent = inF;
            Unbench(inF, at);

            tagReadyAt[playerSide ? 0 : 1] = Time.time + tagCooldown;
            impact.DustRing(new Vector3(at.x, 0.08f, at.z), 1.3f);
            hitFlashUntil = Time.time + 0.2f;
            shakeSize = 0.06f;
            camReady = false;
            string name = inF.displayName.ToUpper();
            ImportantPopup(forced ? (playerSide ? $"{name} JUMPS IN!" : $"RIVAL: {name} JUMPS IN!")
                : playerSide ? $"TAG! {name} IS IN!" : $"RIVAL TAGS IN {name}!");
            if (forced) slowMoDone = false; // the last knockout gets its slow motion too
        }

        /// Each frame of a tag team fight: partners jump in for a knocked-out fighter, resting
        /// partners heal a little, and the CPU tags out when it's hurt.
        private void TagTick(bool playerPressedTag)
        {
            if (!TagFight) return;
            if (playerPressedTag) tagWantedUntil = Time.time + 1.5f;
            if (Time.time < tagWantedUntil && CanTag(true))
            {
                tagWantedUntil = 0f;
                TagIn(true, false);
            }

            for (int side = 0; side < 2; side++)
            {
                bool mine = side == 0;
                var f = mine ? player : rival;
                var mate = mine ? playerMate : rivalMate;
                if (!f.IsKO || mate == null || mate.IsKO)
                {
                    downSince[side] = -1f;
                    continue;
                }
                // Let the knockout's slow-motion fall play out, then the partner jumps in.
                if (slowMo != null) continue;
                if (downSince[side] < 0f)
                {
                    downSince[side] = Time.time;
                    ImportantPopup(mine ? $"{f.displayName.ToUpper()} IS DOWN!" : $"{f.displayName.ToUpper()} IS DOWN! ONE MORE!");
                }
                else if (Time.time - downSince[side] > 1.3f)
                {
                    downSince[side] = -1f;
                    TagIn(mine, true);
                }
            }

            foreach (var mate in new[] { playerMate, rivalMate })
            {
                if (mate == null || mate.IsKO || !benchHealth.TryGetValue(mate, out var was)) continue;
                float full = mate.moves.maxHealth;
                mate.Heal(full * restHealPerSecond * Time.deltaTime, was + full * restHealMax);
            }

            // The CPU tags out when it's hurt and its partner is in better shape.
            if (Time.time > rivalTagThinkAt && CanTag(false))
            {
                rivalTagThinkAt = Time.time + 0.5f;
                float mine = rival.Health / rival.moves.maxHealth, theirs = rivalMate.Health / rivalMate.moves.maxHealth;
                if (mine < 0.4f && theirs > mine + 0.2f && Random.value < 0.35f) TagIn(false, false);
            }
        }

        /// Your partner's picture was clicked (computers; phones go through GorillaTouch.tagZone).
        private bool partnerClicked;

        /// Tag team: who is resting outside the ring, with their health, next to your health bar.
        /// Yours glows blue when it can tag in: tap it (or TAG, or P) to swap.
        private void PartnerPanel(Rect r, GorillaFighter mate, bool fromRight, bool ready, float s)
        {
            if (mate == null) return;
            if (ready)
            {
                float glow = 0.45f + 0.35f * Mathf.Sin(Time.time * 6f);
                Fill(new Rect(r.x - 3 * s, r.y - 3 * s, r.width + 6 * s, r.height + 6 * s), new Color(0.3f, 0.7f, 1f, glow));
            }
            Fill(r, new Color(0f, 0f, 0f, 0.55f));
            float pic = r.height - 4 * s;
            var picRect = new Rect(fromRight ? r.x + 2 * s : r.xMax - pic - 2 * s, r.y + 2 * s, pic, pic);
            int idx = RosterIndex(mate);
            var tex = portraits != null && idx >= 0 && idx < portraits.Length ? portraits[idx] : null;
            GUI.color = mate.IsKO ? new Color(0.35f, 0.35f, 0.35f, 1f) : Color.white;
            if (tex != null) GUI.DrawTexture(picRect, tex, ScaleMode.ScaleToFit, true);
            GUI.color = Color.white;
            float tx = fromRight ? picRect.xMax + 4 * s : r.x + 4 * s, tw = r.width - pic - 10 * s;
            var name = new GUIStyle(GUI.skin.label) { fontSize = Mathf.Max(7, (int)(r.height * 0.44f)), fontStyle = FontStyle.Bold, wordWrap = false, clipping = TextClipping.Clip,
                alignment = fromRight ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight, padding = new RectOffset(0, 0, 0, 0) };
            name.normal.textColor = mate.IsKO ? Color.gray : ready ? new Color(0.45f, 0.8f, 1f) : Color.white;
            string state = mate.IsKO ? "OUT" : ready ? (touch.Active ? "TAP TO TAG" : "CLICK TO TAG") : "PARTNER";
            string text = $"{state}  {mate.displayName}";
            // Too long for the box: drop the word in front, then shrink the letters.
            if (name.CalcSize(new GUIContent(text)).x > tw && !ready && !mate.IsKO) text = mate.displayName;
            float wide = name.CalcSize(new GUIContent(text)).x;
            if (wide > tw) name.fontSize = Mathf.Max(6, (int)(name.fontSize * tw / wide));
            GUI.Label(new Rect(tx, r.y + 1 * s, tw, r.height * 0.55f), text, name);
            Bar(new Rect(tx, r.y + r.height * 0.6f, tw, r.height * 0.34f), mate.Health / mate.moves.maxHealth, fromRight);
        }

        /// A popup that the next few small ones ("3 HITS!", "RAGE!") don't cover for a moment.
        private void ImportantPopup(string text)
        {
            popupLockUntil = 0f;
            Popup(text);
            popupLockUntil = Time.time + 1.4f;
        }

        /// What the TAG button says on a phone, or null to hide it.
        private string TagButtonText()
        {
            if (!TagFight || playerMate.IsKO || FightOver) return null;
            float wait = tagReadyAt[0] - Time.time;
            return wait > 0f ? $"TAG\n{Mathf.CeilToInt(wait)}" : "TAG";
        }

        // ----- Picking a team on the select screen -----

        /// Tapping a card: it becomes your lead and the old lead becomes the partner.
        /// Tapping the partner swaps the two.
        private static void TeamTap(ref int lead, ref int partner, int tapped)
        {
            if (tapped == lead) return;
            if (tapped == partner) { partner = lead; lead = tapped; return; }
            partner = lead;
            lead = tapped;
        }

        /// A/D or W/S on the select screen: the next fighter for the lead, skipping the partner.
        private int StepPick(int pick, int skip, int dir)
        {
            int n = roster.Length;
            int next = (pick + dir + n) % n;
            if (tagMode && next == skip && n > 2) next = (next + dir + n) % n;
            return next;
        }
    }
}
