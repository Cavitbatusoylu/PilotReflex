using System;
using System.Linq;
using System.Collections.Generic;

namespace PilotReflexChallenge.Models;

public sealed class Participant
{
    public uint SessionId { get; set; }

    public string FirstName { get; set; } = "";

    public string LastName { get; set; } = "";

    public List<uint> Attempts { get; } = new(3);

    public uint ReactionUs { get; set; }

    public DateTime TestDate { get; set; }

    public string FullName => $"{FirstName} {LastName}";

    public decimal ReactionMs => ReactionUs / 1000m;

    public int AttemptCount => Attempts.Count;

    public bool IsCompleted => AttemptCount == 3;

    public void AddAttempt(uint reactionUs)
    {
        if (IsCompleted)
            return;

        Attempts.Add(reactionUs);

        if (AttemptCount == 1 || reactionUs < ReactionUs)
        {
            ReactionUs = reactionUs;
            TestDate = DateTime.Now;
        }
    }
}