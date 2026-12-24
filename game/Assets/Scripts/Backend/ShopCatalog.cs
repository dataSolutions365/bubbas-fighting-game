using System.Collections.Generic;

namespace Bubba.Backend
{
    /// Everything the shop sells. Prices must match price() in
    /// firebase/firestore.rules, which is what really charges for them
    /// (firebase/functions/test/catalog.test.ts checks the two agree).
    public static class ShopCatalog
    {
        public static List<CatalogAbility> All() => new List<CatalogAbility>
        {
            // ----- Specials -----
            new CatalogAbility { id = "roar", name = "Roar", cost = 50, tier = 1, description = "Staggers the opponent if they are close." },
            new CatalogAbility { id = "pounce", name = "Pounce", cost = 50, tier = 1, description = "Leap forward and strike from mid range." },
            new CatalogAbility { id = "charge", name = "Charge", cost = 80, tier = 1, description = "Run through the opponent." },
            new CatalogAbility { id = "thick-hide", name = "Thick Hide", cost = 120, tier = 2, description = "Take half damage for 4 seconds." },
            new CatalogAbility { id = "maul", name = "Maul", cost = 150, tier = 2, fighterId = "bear", description = "Bear only. Grab and three heavy swipes." },
            new CatalogAbility { id = "chest-beat", name = "Chest Beat", cost = 150, tier = 2, fighterId = "gorilla", description = "Jacke Nelson only. +30% power for 6 seconds." },
            new CatalogAbility { id = "arena-smash", name = "Arena Smash", cost = 50, tier = 1, fighterId = "gorilla", description = "A punch into another arena!" },
            new CatalogAbility { id = "punch-flurry", name = "Punch Flurry", cost = 50, tier = 1, fighterId = "hedgehog", description = "Twelve punches in one second." },
            new CatalogAbility { id = "speed-kick", name = "Speed Kick", cost = 50, tier = 1, fighterId = "hedgehog", description = "A kick into another arena!" },
            new CatalogAbility { id = "spiky-ball", name = "Spiky Ball", cost = 80, tier = 1, fighterId = "hedgehog", description = "Curl up and roll through them." },
            new CatalogAbility { id = "whirlwind", name = "Whirlwind", cost = 50, tier = 1, fighterId = "warrior", description = "Spin right through them, blade out." },
            new CatalogAbility { id = "sky-cutter", name = "Sky Cutter", cost = 80, tier = 1, fighterId = "warrior", description = "A rising cut that throws them into the air." },
            new CatalogAbility { id = "shuriken", name = "Shuriken", cost = 40, tier = 1, fighterId = "warrior", description = "Throw three spinning stars. Duck or jump to dodge them." },
            new CatalogAbility { id = "hurricane-kick", name = "Hurricane Kick", cost = 70, tier = 1, fighterId = "warrior", description = "Spin through the air, kicking again and again." },
            new CatalogAbility { id = "quill-burst", name = "Quill Burst", cost = 120, tier = 2, fighterId = "hedgehog", description = "Spikes blast them away." },
            new CatalogAbility { id = "quake-slam", name = "Quake Slam", cost = 50, tier = 1, fighterId = "dino", description = "Intaragias only. Jump up and shake the floor so they fall over." },
            new CatalogAbility { id = "tail-whirl", name = "Tail Whirl", cost = 80, tier = 1, fighterId = "dino", description = "Intaragias only. Spin round and smack them away with the tail." },
            new CatalogAbility { id = "fire-tornado", name = "Fire Tornado", cost = 120, tier = 2, fighterId = "fireking", description = "Fire King only. A twisting column of fire drags them in, burns them round and round and throws them out on fire." },
            new CatalogAbility { id = "saw-frenzy", name = "Saw Frenzy", cost = 40, tier = 1, fighterId = "metalzinc", description = "Metal Zinc only. Saws spinning, he rips into them: ten slashes and a rising cut." },
            new CatalogAbility { id = "frisbee-saws", name = "Frisbee Saws", cost = 90, tier = 2, fighterId = "metalzinc", description = "Metal Zinc only. Both saw hands fly off, curve round them and boomerang back. Duck or jump to dodge." },
            new CatalogAbility { id = "gatling-arms", name = "Gatling Arms", cost = 120, tier = 2, fighterId = "metalzinc", description = "Metal Zinc only. Guns fold out of his arms and spray bullets. Duck, jump or block." },
            new CatalogAbility { id = "magnet-pull", name = "Magnet Pull", cost = 70, tier = 1, fighterId = "metalzinc", description = "Metal Zinc only. A magnet in his chest yanks them in, straight onto a saw." },
            new CatalogAbility { id = "rocket-stomp", name = "Rocket Stomp", cost = 80, tier = 1, fighterId = "metalzinc", description = "Metal Zinc only. Boot jets blast him up and over, and he slams down on top of them." },
            new CatalogAbility { id = "flame-wave", name = "Flame Wave", cost = 50, tier = 1, fighterId = "fireking", description = "Fire King only. He cuts into the floor and a wall of fire rolls at them. Jump over it or burn." },
            new CatalogAbility { id = "magma-lunge", name = "Magma Lunge", cost = 80, tier = 1, fighterId = "fireking", description = "Fire King only. In with the burning blade: one big cut that sets them on fire." },
            new CatalogAbility { id = "chrome-whip", name = "Chrome Whip", cost = 50, tier = 1, fighterId = "chromesea", description = "Chrome Sea only. Her arm turns into a whip of liquid chrome that wraps them, reels them in and knocks them flying." },
            new CatalogAbility { id = "mercury-geyser", name = "Mercury Geyser", cost = 110, tier = 2, fighterId = "chromesea", description = "Chrome Sea only. A pool of chrome chases them across the floor, then bursts up under them. Keep moving." },
            new CatalogAbility { id = "piston-punch", name = "Piston Punch", cost = 50, tier = 1, fighterId = "megaton", description = "Megaton only. He winds up a steel arm and the punch sends a shockwave along the floor." },
            new CatalogAbility { id = "megaton-drop", name = "Megaton Drop", cost = 120, tier = 2, fighterId = "megaton", description = "Megaton only. A huge leap, and all 9 feet of him comes down on top of them." },
            new CatalogAbility { id = "frost-nova", name = "Frost Nova", cost = 50, tier = 1, fighterId = "icequeen", description = "Ice Queen only. A ring of ice spikes bursts out all round her and freezes anyone close." },
            new CatalogAbility { id = "blizzard", name = "Blizzard", cost = 120, tier = 2, fighterId = "icequeen", description = "Ice Queen only. A freezing gale blows them back across the floor, slows them, and freezes them solid." },
            new CatalogAbility { id = "knights-riposte", name = "Knight's Riposte", cost = 60, tier = 1, fighterId = "siraurelius", description = "Sir Aurelius only. Sword up in guard: swing at him and he parries and cuts you down." },
            new CatalogAbility { id = "javelin-rain", name = "Javelin Rain", cost = 120, tier = 2, fighterId = "siraurelius", description = "Sir Aurelius only. He hurls a javelin into the sky and five come raining down on them." },
            new CatalogAbility { id = "frenzy", name = "Frenzy", cost = 250, tier = 3, premiumOnly = true, description = "Premium. Attack 40% faster for 5 seconds." },

            // ----- Weapons: one equipped per fighter -----
            Weapon("iron-hammer", "Iron Hammer", 150, "gorilla", "hammer", 1.25f, "A heavier head on the war hammer. Hammer swings hit 25% harder."),
            Weapon("spiked-gauntlets", "Spiked Gauntlets", 120, "gorilla", "fists", 1.2f, "Studded armored fists. Punches hit 20% harder."),
            Weapon("brass-knuckles", "Brass Knuckles", 120, "hedgehog", "fists", 1.2f, "Punches hit 20% harder."),
            Weapon("spike-sneakers", "Spike Sneakers", 120, "hedgehog", "feet", 1.2f, "Kicks hit 20% harder."),
            Weapon("razor-claws", "Razor Claws", 150, "dino", "fists", 1.2f, "Claw swipes hit 20% harder."),
            Weapon("tail-spikes", "Tail Spikes", 150, "dino", "tail", 1.25f, "Tail smacks and sweeps hit 25% harder."),
            Weapon("tempered-blade", "Tempered Blade", 150, "warrior", "blade", 1.2f, "A sharper sword. Sword cuts hit 20% harder."),
            Weapon("steel-boots", "Steel Boots", 100, "warrior", "feet", 1.2f, "Kicks hit 20% harder."),

            // ----- Fighters to unlock. The gorilla and hedgehog are free. -----
            Fighter("dino", "Intaragias", 400),
            Fighter("warrior", "Phantom Warrior", 400),
            Fighter("fireking", "Fire King", 400),
            Fighter("chromesea", "Chrome Sea", 400),
            Fighter("megaton", "Megaton", 600),
            Fighter("icequeen", "Ice Queen", 400),
            Fighter("metalzinc", "Metal Zinc", 500),
            Fighter("siraurelius", "Sir Aurelius", 500),
        };

        /// The shop item that unlocks a fighter.
        public static string FighterItem(string fighterId) => "fighter-" + fighterId;

        private static CatalogAbility Fighter(string fighterId, string name, long cost) =>
            new CatalogAbility { id = FighterItem(fighterId), name = name, cost = cost, tier = 1, fighterId = fighterId, kind = "fighter", description = $"Unlock {name} to fight as them." };

        private static CatalogAbility Weapon(string id, string name, long cost, string fighter, string gear, float boost, string description) =>
            new CatalogAbility { id = id, name = name, cost = cost, tier = 1, fighterId = fighter, kind = "weapon", gear = gear, boost = boost, description = description };

        /// Every new player owns these from the start (same list as the rules).
        public static readonly string[] StarterItems = { "roar", "pounce", "arena-smash", "punch-flurry", "speed-kick", "quake-slam", "whirlwind", "sky-cutter", "shuriken", "hurricane-kick" };
    }
}
