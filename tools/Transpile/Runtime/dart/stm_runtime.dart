// SPDX-License-Identifier: MIT
// The hand-written part of the Dart target. tools/Transpile copies it beside what it writes.
import 'dart:typed_data';

final Uint16List emptyU16 = Uint16List(0);
final Int32List emptyI32 = Int32List(0);
final Float64List emptyF64 = Float64List(0);

/// The UTF-16 units of a string, which is the one copy a span over a string costs.
Uint16List chars(String text) => Uint16List.fromList(text.codeUnits);

/// What stackalloc lowers to: one list per element type that calls take zeroed runs from and give back in order, so
/// a call allocates nothing. A run that does not fit starts a longer list, and the runs handed out before it stay in
/// the old one, which their callers still hold. An isolate has its own.
final class StackArena {
	Uint16List u16 = Uint16List(1024);
	int u16Top = 0;
	Int32List i32 = Int32List(1024);
	int i32Top = 0;
	Float64List f64 = Float64List(1024);
	int f64Top = 0;

	int allocU16(int count) {
		if (u16Top + count > u16.length) {
			u16 = Uint16List(u16.length * 2 > count ? u16.length * 2 : count);
			u16Top = 0;
		}
		final offset = u16Top;
		u16Top = offset + count;
		u16.fillRange(offset, offset + count, 0);
		return offset;
	}

	void freeU16(Uint16List array, int offset) {
		if (identical(array, u16)) {
			u16Top = offset;
		}
	}

	int allocI32(int count) {
		if (i32Top + count > i32.length) {
			i32 = Int32List(i32.length * 2 > count ? i32.length * 2 : count);
			i32Top = 0;
		}
		final offset = i32Top;
		i32Top = offset + count;
		i32.fillRange(offset, offset + count, 0);
		return offset;
	}

	void freeI32(Int32List array, int offset) {
		if (identical(array, i32)) {
			i32Top = offset;
		}
	}

	int allocF64(int count) {
		if (f64Top + count > f64.length) {
			f64 = Float64List(f64.length * 2 > count ? f64.length * 2 : count);
			f64Top = 0;
		}
		final offset = f64Top;
		f64Top = offset + count;
		f64.fillRange(offset, offset + count, 0);
		return offset;
	}

	void freeF64(Float64List array, int offset) {
		if (identical(array, f64)) {
			f64Top = offset;
		}
	}
}

final StackArena stack = StackArena();
