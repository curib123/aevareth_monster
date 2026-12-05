namespace Aevareth.Adventure
{
    public static partial class BattleSkills
    {
        internal const string RemovedCrownwakeRoarId = "light-crownwake-roar";

        // Pre-arsenal checkpoints stored remaining uses only. Preserve spent casts when caps shrink or IDs merge.
        internal static int MaximumUsesBeforeArsenal(string id)
        {
            switch (id)
            {
                case "psychic-orbitfall-breaker":
                    return 5;
                case "grass-grove-focus":
                case "grass-root-aegis":
                case "grass-thornbind":
                case "poison-venomglass-dart":
                case "grass-grovebark-bulwark":
                case "grass-monolith-ward":
                case "air-vortex-snare":
                case "air-zephyr-shell":
                case "electric-capacitor-hum":
                case "electric-faraday-lattice":
                case "fire-smoke-screen-hex":
                case "fire-ember-mantle":
                case "ice-crystal-poise":
                case "ice-glacial-bastion":
                case "water-mirrorpool-shield":
                case "dark-nightfall-pact":
                case "dark-umbral-veil":
                case "light-dawnward-purge":
                case "light-blinding-glare":
                case "light-sanctum-aegis":
                case "poison-toxin-gland-surge":
                case "poison-thornshell-ward":
                case "psychic-prism-mind-ward":
                    return 10;
                case "poison-venom-rupture":
                case "grass-rootbind-crush":
                case "electric-voltstride-knee":
                case "water-brine-veil":
                case "water-waterlogged-drag":
                case "dark-wraithstep-slash":
                case "light-radiant-lance-charge":
                case "psychic-thought-siphon":
                case "electric-stormveil-surge":
                case "fire-cinderstorm-nova":
                case "water-tidebloom-surge":
                case "dark-eclipse-shroud":
                case "light-dawnbreak-halo":
                case "poison-miasma-bloom":
                case "psychic-mindquake-dome":
                case "grass-rootfist-barrage":
                case "electric-voltpunch-chain":
                case "fire-emberfist-flurry":
                case "dark-nightclaw-triple":
                case "psychic-echo-palm-series":
                case "light-prism-lance-salvo":
                    return 12;
                case "electric-lightning-dash":
                case "air-skyfang-blitz":
                case "dark-moonclaw-rend":
                case "grass-bramblequake-stomp":
                case "air-emberwake-gale":
                case "air-swiftwing-rush":
                case "fire-pyreclaw-swipe":
                case "ice-frostbite-fang":
                case "water-tidal-hammerfin":
                case "dark-hexfang-bite":
                case "poison-nettle-lash":
                case "psychic-foresight-palm":
                case "grass-quakeroot-ring":
                case "air-skyspiral-cyclone":
                case "ice-whiteout-basin":
                case "water-torrent-combo":
                case "air-gale-talon-volley":
                case "ice-hailstep-volley":
                case "poison-venomthorn-spray":
                    return 15;
                case "grass-leafsplit-volley":
                    return 18;
                case "grass-thornspire-barrage":
                case "air-featherfan-flurry":
                case "electric-tidecall-arc":
                case "electric-chainspark-lash":
                case "fire-cinder-brand":
                case "fire-flarecaster-salvo":
                case "ice-rimeshard-volley":
                case "ice-glacier-needle":
                case "water-riptide-lance":
                case "dark-gloomshard-spread":
                case "light-sunpierce-ray":
                case "poison-toxic-spore-rain":
                case "psychic-psyshard-sigil":
                case "psychic-mindwave-ripple":
                    return 20;
                case "grass-leaf-dart":
                case "grass-seed-lance":
                case "water-pressure-needle":
                case "electric-lightning-strike":
                case "dark-nightraven-volley":
                case "dark-abyssal-orb":
                    return 25;
                default: return BattleSkillPipeline.Find(id)?.MaxUses ?? Find(MigrateRetiredId(id))?.MaxUses ?? 0;
            }
        }
    }
}
