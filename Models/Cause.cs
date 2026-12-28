namespace StutterSherlock.Models;

public enum CauseKind { Standby, Memory, Disk, Cpu, Background, Network, Game, Unknown }

/// <summary>Confidence: kural tabanlı tahmini güven, ölçülmüş olasılık değil.</summary>
public sealed record Cause(CauseKind Kind, string Title, string Message, int Confidence);
