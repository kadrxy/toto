namespace TrialsOverlay.Core;

/// <summary>
/// A player as the server shows them (release 1.3.0): the in-game name (else the Discord name) and, when the person has an
/// outlasttrialsstats.com profile, the avatar number (<c>player_icon_NN</c>), the prestige and the level. Each of the three is
/// null when the server sent none.
/// </summary>
public sealed record PlayerCard(string Name, int? Icon, int? Prestige, int? Level);

/// <summary>One person on the contributors list: the player and the number of codes they added.</summary>
public sealed record Contributor(PlayerCard Player, int Count);

/// <summary>The caller's own vote on a community code.</summary>
public enum CodeVote { None, Up, Down }

/// <summary>
/// What the server says about one community code: who added it (null for a code from the base archive), the counted
/// up and down votes, the caller's own vote, and whether the caller contributed it (<see cref="Own"/>: the server
/// answers a vote on it with "none", so it shows no vote row; final review M1).
/// </summary>
public sealed record CodeMeta(PlayerCard? By, int Up, int Down, CodeVote Mine, bool Own = false);
