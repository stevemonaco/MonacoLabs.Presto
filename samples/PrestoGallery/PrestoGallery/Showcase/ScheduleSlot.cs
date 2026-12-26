namespace PrestoGallery.Showcase;

/// <summary>
/// A place on a <see cref="SchedulePanel"/>: a day's column, a time in minutes and one of the lanes overlapping events share.
/// With no length it is a mark centered on its time, and in column -1 it lies in the hour gutter.
/// </summary>
public readonly record struct ScheduleSlot(int Column, int Start, int Minutes, int Lane = 0, int Lanes = 1);
