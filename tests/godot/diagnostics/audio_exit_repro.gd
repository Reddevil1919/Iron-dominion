extends SceneTree

# Minimal engine-only diagnostic. Run with --headless --verbose, both
# with and without --fixed-fps 60. The process log shows retained instances.

func _initialize() -> void:
	_run.call_deferred()

func _run() -> void:
	var sound := AudioStreamWAV.new()
	sound.format = AudioStreamWAV.FORMAT_16_BITS
	sound.mix_rate = 24000
	sound.loop_mode = AudioStreamWAV.LOOP_FORWARD
	sound.loop_end = 24000
	var data := PackedByteArray()
	data.resize(48000)
	sound.data = data
	for _cycle in range(4):
		var player := AudioStreamPlayer.new()
		root.add_child(player)
		player.stream = sound
		player.play()
		await process_frame
		player.queue_free()
		await process_frame
	print("Audio exit diagnostic completed.")
	quit()
