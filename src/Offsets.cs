namespace InFalsusAutoPlay;

internal static class Offsets
{
	internal static class Engine
	{
		internal static int CursorRaw = 16;

		internal static int CursorClamped = 152;

		internal static int ChartTime = 208;

		internal static int Input = 88;
	}

	internal static class SafeArea
	{
		internal static int SafeDuration = 24;

		internal static int ForcedMiss = 32;

		internal static int GroupMark = 64;

		internal static int NoteMark = 72;

		internal static int InWindow = 80;

		internal static int OnBar = 81;

		internal static int StartOk = 82;

		internal const double SafeDurationFull = 300.0;

		internal const double ForcedMissValue = 500.0;
	}

	internal static class InputLane
	{
		internal static int Stride = 24;

		internal static int PressEdge = 0;

		internal static int Held = 1;

		internal static int Consumed = 2;

		internal static int JudgeTime = 8;

		internal static int LastInput = 16;
	}

	internal static class Note
	{
		internal static int Size = 128;

		internal static int Id = 0;

		internal static int GroupId = 8;

		internal static int Side = 16;

		internal static int Type = 20;

		internal static int StartMs = 24;

		internal static int EndMs = 28;

		internal static int StartX = 40;

		internal static int EndX = 52;

		internal static int StartWidth = 64;

		internal static int EndWidth = 76;

		internal static int DeltaMs = 80;

		internal static int Judged = 112;

		internal static int Flags = 116;

		internal static int LaneFirst = 120;

		internal static int LaneLast = 124;
	}

	internal static class Plane
	{
		internal const int None = 0;

		internal const int Main = 1;

		internal const int Shift = 2;

		internal const int Space = 3;

		internal const int Sky = 4;

		internal const int LaneCount = 6;
	}

	internal static class NoteType
	{
		internal const int SkyFlick = 4;

		internal const int SkyBar = 5;
	}

	internal static class Judgement
	{
		internal static int Size = 40;

		internal static int OffsetMs = 8;

		internal static int Grade = 32;

		internal static int Judged = 33;
	}

	internal static class Track
	{
		internal static int SkyCursor = 368;

		internal static int SkyCursorRenderer = 376;

		internal static int SkyGhostCursor = 416;

		internal static int CursorExtras = 424;

		internal static int Engine = 2096;
	}

	internal static class NotePlayer
	{
		internal static int NoteList = 48;

		internal static int ChartObject = 64;
	}

	internal static class ChartObject
	{
		internal static int PlaneArrays = 16;

		internal static int GroupDict = 56;
	}

	internal static class PlaneHolder
	{
		internal static int NoteArray = 16;

		internal static int Count = 40;
	}

	internal static class Runtime
	{
		internal const int ArrayDataOffset = 32;

		internal const int ListItems = 16;

		internal const int ListSize = 24;

		internal const int DictEntries = 24;

		internal const int DictCount = 32;

		internal const int DictEntrySize = 24;

		internal const int DictEntryKey = 8;

		internal const int DictEntryValue = 16;

		internal const int GroupEntrySize = 32;

		internal const int GroupEntryKey = 8;

		internal const int GroupEntryValue = 16;

		internal const int MemoryObject = 0;

		internal const int MemoryIndex = 8;
	}

	internal static void Resolve()
	{
		Engine.CursorRaw = FieldResolver.Field("_lD", "_ReA", Engine.CursorRaw);
		Engine.CursorClamped = FieldResolver.Field("_lD", "_WeA", Engine.CursorClamped);
		Engine.ChartTime = FieldResolver.Field("_lD", "_AEA", Engine.ChartTime);
		Engine.Input = FieldResolver.Field("_lD", "_SeA", Engine.Input);
		SafeArea.SafeDuration = FieldResolver.Embedded("_lD", "_seA", "_qD", "_SEA", SafeArea.SafeDuration);
		SafeArea.ForcedMiss = FieldResolver.Embedded("_lD", "_seA", "_qD", "_tEA", SafeArea.ForcedMiss);
		SafeArea.GroupMark = FieldResolver.Embedded("_lD", "_seA", "_qD", "_vEA", SafeArea.GroupMark);
		SafeArea.NoteMark = FieldResolver.Embedded("_lD", "_seA", "_qD", "_VEA", SafeArea.NoteMark);
		SafeArea.InWindow = FieldResolver.Embedded("_lD", "_seA", "_qD", "_wEA", SafeArea.InWindow);
		SafeArea.OnBar = FieldResolver.Embedded("_lD", "_seA", "_qD", "_WEA", SafeArea.OnBar);
		SafeArea.StartOk = FieldResolver.Embedded("_lD", "_seA", "_qD", "_xEA", SafeArea.StartOk);
		Note.Id = FieldResolver.Field("_cA", "_mD", Note.Id);
		Note.GroupId = FieldResolver.Field("_cA", "_MD", Note.GroupId);
		Note.Side = FieldResolver.Field("_cA", "_nD", Note.Side);
		Note.Type = FieldResolver.Field("_cA", "_ND", Note.Type);
		Note.StartMs = FieldResolver.Field("_cA", "_oD", Note.StartMs);
		Note.EndMs = FieldResolver.Field("_cA", "_OD", Note.EndMs);
		Note.StartX = FieldResolver.Embedded("_cA", "_pD", "_Y", "_yd", Note.StartX);
		Note.EndX = FieldResolver.Embedded("_cA", "_PD", "_Y", "_yd", Note.EndX);
		Note.StartWidth = FieldResolver.Embedded("_cA", "_qD", "_Y", "_yd", Note.StartWidth);
		Note.EndWidth = FieldResolver.Embedded("_cA", "_QD", "_Y", "_yd", Note.EndWidth);
		Note.DeltaMs = FieldResolver.Field("_cA", "_rD", Note.DeltaMs);
		Note.Judged = FieldResolver.Field("_cA", "_tD", Note.Judged);
		Note.Flags = FieldResolver.Field("_cA", "_TD", Note.Flags);
		Note.LaneFirst = FieldResolver.Field("_cA", "_uD", Note.LaneFirst);
		Note.LaneLast = FieldResolver.Field("_cA", "_UD", Note.LaneLast);
		Judgement.OffsetMs = FieldResolver.Field("_EI", "_Unb", Judgement.OffsetMs);
		Judgement.Grade = FieldResolver.Field("_EI", "_Wnb", Judgement.Grade);
		Judgement.Judged = FieldResolver.Field("_EI", "_xnb", Judgement.Judged);
		Track.SkyCursor = FieldResolver.Field("Track", "skyCursor", Track.SkyCursor);
		Track.SkyCursorRenderer = FieldResolver.Field("Track", "skyCursorMeshRenderer", Track.SkyCursorRenderer);
		Track.SkyGhostCursor = FieldResolver.Field("Track", "skyGhostCursor", Track.SkyGhostCursor);
		Track.CursorExtras = FieldResolver.Field("Track", "cursorExtrasContainer", Track.CursorExtras);
		Track.Engine = FieldResolver.Field("Track", "_dnA", Track.Engine);
		NotePlayer.ChartObject = FieldResolver.Field("LogicalNotePlayer", "_He", NotePlayer.ChartObject);
		ChartObject.PlaneArrays = FieldResolver.Field("_R", "_qC", ChartObject.PlaneArrays);
		ChartObject.GroupDict = FieldResolver.Field("_R", "_SC", ChartObject.GroupDict);
		PlaneHolder.NoteArray = FieldResolver.Field("_eA", "_Ke", PlaneHolder.NoteArray);
		PlaneHolder.Count = FieldResolver.Field("_eA", "_Le", PlaneHolder.Count);
		InputLane.PressEdge = FieldResolver.Field("_OD", "_pEA", InputLane.PressEdge);
		InputLane.Held = FieldResolver.Field("_OD", "_PEA", InputLane.Held);
		InputLane.Consumed = FieldResolver.Field("_OD", "_qEA", InputLane.Consumed);
		InputLane.JudgeTime = FieldResolver.Field("_OD", "_QEA", InputLane.JudgeTime);
		InputLane.LastInput = FieldResolver.Field("_OD", "_rEA", InputLane.LastInput);
		NotePlayer.NoteList = FieldResolver.TupleItem("LogicalNotePlayer", "_he", "Item2", NotePlayer.NoteList);
	}
}
