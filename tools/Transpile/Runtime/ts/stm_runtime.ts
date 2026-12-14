// SPDX-License-Identifier: MIT
// The hand-written part of the TypeScript target. tools/Transpile copies it beside what it writes.

export const emptyU16 = new Uint16Array(0);
export const emptyI32 = new Int32Array(0);
export const emptyF64 = new Float64Array(0);

/** The UTF-16 units of a string, which is the one copy a span over a string costs. */
export function chars(text: string): Uint16Array {
	const units = new Uint16Array(text.length);
	for (let i = 0; i < text.length; i++) {
		units[i] = text.charCodeAt(i);
	}
	return units;
}

/**
 * Copies a run of one array into another, or within one array as memmove does, and allocates nothing: `set` of a
 * `subarray` would allocate the view.
 */
export function arrayCopy<T extends Uint16Array | Int32Array | Float64Array | unknown[]>(
	source: T, sourceOffset: number, target: T, targetOffset: number, count: number): void {
	if (source === target) {
		target.copyWithin(targetOffset, sourceOffset, sourceOffset + count);
		return;
	}
	for (let i = 0; i < count; i++) {
		target[targetOffset + i] = source[sourceOffset + i];
	}
}

/**
 * What stackalloc lowers to: one array per element type that calls take zeroed runs from and give back in order, so
 * a call allocates nothing. A run that does not fit starts a longer array, and the runs handed out before it stay
 * in the old one, which their callers still hold.
 */
class StackArena {
	u16: Uint16Array = new Uint16Array(1024);
	u16Top: number = 0;
	i32: Int32Array = new Int32Array(1024);
	i32Top: number = 0;
	f64: Float64Array = new Float64Array(1024);
	f64Top: number = 0;

	allocU16(count: number): number {
		if (this.u16Top + count > this.u16.length) {
			this.u16 = new Uint16Array(Math.max(this.u16.length * 2, count));
			this.u16Top = 0;
		}
		const offset = this.u16Top;
		this.u16Top = offset + count;
		this.u16.fill(0, offset, offset + count);
		return offset;
	}

	freeU16(array: Uint16Array, offset: number): void {
		if (array === this.u16) {
			this.u16Top = offset;
		}
	}

	allocI32(count: number): number {
		if (this.i32Top + count > this.i32.length) {
			this.i32 = new Int32Array(Math.max(this.i32.length * 2, count));
			this.i32Top = 0;
		}
		const offset = this.i32Top;
		this.i32Top = offset + count;
		this.i32.fill(0, offset, offset + count);
		return offset;
	}

	freeI32(array: Int32Array, offset: number): void {
		if (array === this.i32) {
			this.i32Top = offset;
		}
	}

	allocF64(count: number): number {
		if (this.f64Top + count > this.f64.length) {
			this.f64 = new Float64Array(Math.max(this.f64.length * 2, count));
			this.f64Top = 0;
		}
		const offset = this.f64Top;
		this.f64Top = offset + count;
		this.f64.fill(0, offset, offset + count);
		return offset;
	}

	freeF64(array: Float64Array, offset: number): void {
		if (array === this.f64) {
			this.f64Top = offset;
		}
	}
}

export const Stack = new StackArena();
