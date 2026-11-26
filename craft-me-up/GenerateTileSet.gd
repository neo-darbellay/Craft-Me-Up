@tool
extends EditorScript


const TILE_SIZE = Vector2i(16, 16)

const TILESET_NAME = "res://sprites/world_tileset.tres"

const TEXTURES = [
	"res://sprites/Obstacle_Bedrock.png",
	"res://sprites/Floor_Grass_Plain.png",
	"res://sprites/Floor_Stone.png",
	"res://sprites/Floor_Sand.png"
]


func _run() -> void:
	# Create the tileset
	var tileset = TileSet.new()
	tileset.tile_size = TILE_SIZE

	# Add each texture as an atlas source
	for path in TEXTURES:
		var texture = load(path)

		if texture == null:
			push_error("Could not load texture: " + path)
			continue

		var atlas = TileSetAtlasSource.new()
		atlas.texture = texture
		atlas.texture_region_size = TILE_SIZE

		# Create the base tile
		atlas.create_tile(Vector2i.ZERO)

				# Create four alternative rotations
		for i in range(4):
			var id = i + 1
			atlas.create_alternative_tile(Vector2i.ZERO, id)

			var data = atlas.get_tile_data(Vector2i.ZERO, id)

			match i:
				0: # 0 degrees
					pass
				1: # 90 degrees
					data.transpose = true
					data.flip_h = true
				2: # 180 degrees
					data.flip_h = true
					data.flip_v = true
				3: # 270 degrees
					data.transpose = true
					data.flip_v = true

		# Add the atlas to the tileset
		tileset.add_source(atlas)

	# Save the tileset
	var error = ResourceSaver.save(
		tileset,
		TILESET_NAME
	)

	if error == OK:
		print("World tileset created successfully!")
	else:
		push_error("Failed to save tileset: " + str(error))
