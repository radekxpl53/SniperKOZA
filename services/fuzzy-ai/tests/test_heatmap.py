import pandas as pd

from app.parser.heatmap import build_heatmap_payload, world_to_radar


def test_world_to_radar_projects_mirage_coordinates_in_bounds():
    pos = world_to_radar(-2179.78, 800.37, "de_mirage")
    assert pos is not None
    x, y = pos
    assert 0.15 < x < 0.30
    assert 0.12 < y < 0.25
    assert world_to_radar(0.0, 0.0, "de_nonexistent") is None


def test_build_heatmap_payload_skips_warmup_and_maps_teams():
    deaths_df = pd.DataFrame(
        [
            {
                "is_warmup_period": True,
                "total_rounds_played": 0,
                "attacker_X": -2000.0,
                "attacker_Y": 700.0,
                "user_X": -2100.0,
                "user_Y": 750.0,
                "attacker_steamid": "76561198000000001",
                "user_steamid": "76561198000000002",
                "attacker_name": "WarmupKill",
                "user_name": "Victim",
                "attacker_team_num": 3,
                "user_team_num": 2,
                "weapon": "ak47",
                "headshot": True,
            },
            {
                "is_warmup_period": False,
                "total_rounds_played": 3,
                "attacker_X": -2179.78,
                "attacker_Y": 800.37,
                "user_X": -2134.85,
                "user_Y": 821.58,
                "attacker_steamid": "76561198000000001",
                "user_steamid": "76561198000000002",
                "attacker_name": "Kaparee",
                "user_name": "Target",
                "attacker_team_num": 3,
                "user_team_num": 2,
                "weapon": "awp",
                "headshot": False,
                "noscope": True,
            },
        ]
    )

    payload = build_heatmap_payload("de_mirage", deaths_df, "sample.dem")

    assert payload["hasRadar"] is True
    assert payload["radarImageUrl"] == "/radars/de_mirage.png"
    assert payload["totalKills"] == 1
    assert payload["events"][0]["round"] == 4
    assert payload["events"][0]["attackerSide"] == "CT"
    assert payload["events"][0]["victimSide"] == "T"
    assert payload["events"][0]["noScope"] is True
    assert payload["topWeapons"] == [{"weapon": "awp", "kills": 1}]
