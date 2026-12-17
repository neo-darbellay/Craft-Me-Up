@tool
extends EditorScript

const TILE_SIZE = Vector2i(16, 16)

const TILESET_NAME = "res://assets/tilesets/%s_Tileset.tres"

# Obstacles
const OBSTACLE_TEXTURE = "res://sprites/Obstacle_%s.png"

# Rotation, like in Minecraft: only some blocks have a texture that is randomly turned in the
# world (bedrock, dirt, grass, sand, stone, ...). Cobblestone, planks, leaves, spawners and
# water always look the same. "rotates": true gives the tile its 4 rotation alternatives
# (ids 1 to 4, the generators pick one at random), false gives it only alternative 0.
# The C# side asks the TileSet which alternatives exist (see TileAlternatives.cs), so
# flipping one of these flags is all it takes: no code to change.

# Obstacles and their default health (the order = the TileSet source IDs)
# "health": the obstacle's max HP
# "invincible": true if it can't be damaged (its health is then ignored)
# "collisions": true if it blocks movement (gets a full-tile collision shape)
# "rotates": true if its texture is randomly rotated (see above)
const OBSTACLES = {
	"Cobblestone": { "health": 25, "invincible": false, "collisions": true, "rotates": false },
	"Dirt": { "health": 5, "invincible": false, "collisions": true, "rotates": false },
	"Spawner": { "health": 0, "invincible": true, "collisions": true, "rotates": false },
	"WoodPlanks": { "health": 10, "invincible": false, "collisions": true, "rotates": false },
	"Obsidian": { "health": 100, "invincible": false, "collisions": true, "rotates": false },
	"Ice": { "health": 5, "invincible": false, "collisions": true, "rotates": false },
	"Cactus": { "health": 5, "invincible": false, "collisions": true, "rotates": false },
	"Glowstone": { "health": 5, "invincible": false, "collisions": true, "rotates": false },
	"NetherBricks": { "health": 25, "invincible": false, "collisions": true, "rotates": false },
	"Bookshelf": { "health": 10, "invincible": false, "collisions": true, "rotates": false },
	"CraftingTable": { "health": 10, "invincible": false, "collisions": true, "rotates": false },
	"HayBale": { "health": 10, "invincible": false, "collisions": true, "rotates": false },
}

# Layer 4 = obstacles, separate from world/player
const OBSTACLE_COLLISION_LAYER = 8

# Custom data layers added to the obstacles TileSet (read them in C# with GetCustomData)
const CUSTOM_DATA_HEALTH = "max_health"
const CUSTOM_DATA_INVINCIBLE = "invincible"

# Ground
const GROUND_TEXTURE = "res://sprites/Ground_%s.png"

# "collisions": true if it blocks movement (gets a full-tile collision shape)
# "rotates": true if its texture is randomly rotated (see above)
const GROUND_TEXTURES = {
	"Bedrock": { "collisions": true, "rotates": false },
	"Sand": { "collisions": false, "rotates": false },
	"Stone": { "collisions": false, "rotates": false },
}

# Added after the biome textures and the portal, so the existing source IDs don't move
# (Biomes.cs, MainMenu.cs and shop.tscn use them). Add new ones at the end.
const EXTRA_GROUND_TEXTURES = {
	"Cushion": { "collisions": false, "rotates": false },
	"Snow": { "collisions": false, "rotates": false },
	"Gravel": { "collisions": false, "rotates": false },
	"RedSand": { "collisions": false, "rotates": false },
	"Podzol": { "collisions": false, "rotates": false },
	"Mycelium": { "collisions": false, "rotates": false },
	"Netherrack": { "collisions": false, "rotates": false },
	"SoulSand": { "collisions": false, "rotates": false },
	"DirtPath": { "collisions": false, "rotates": false },
}

# Physics layer 0 of the ground TileSet (layer 1 = world/player, see Enemy.cs)
const GROUND_COLLISION_LAYER = 1

# false: characters walk through water and lava. true: they're blocked (shots still fly over)
const LIQUID_COLLISIONS = false
const LIQUID_COLLISION_LAYER = 16

# Biomes
const BIOMES = [
	"Jungle",
	"Plains",
]

const GRASS_TEXTURE = "res://sprites/Ground_%s_Grass.png"
const WATER_TEXTURE = "res://sprites/Ground_%s_Water.png"
const NETHER_PORTAL_TEXTURE = "res://sprites/Ground_NetherPortal.png"
const LAVA_TEXTURE = "res://sprites/Ground_Lava.png"

# Grass rotates in Minecraft, water is animated and never does
const GRASS_ROTATES = true

# Above Ground
const LEAVES_TEXTURE = "res://sprites/AboveGround_%s_Leaves.png"

# Leaves don't rotate in Minecraft
const LEAVES_ROTATE = false

# Added after the biome leaves, so their source IDs don't move
const EXTRA_ABOVE_GROUND_TEXTURES = [
	"Cherry_Leaves",
	"DeadBush",
	"Spruce_Leaves",
]

const ABOVE_GROUND_TEXTURE = "res://sprites/AboveGround_%s.png"


func _run() -> void:
	_create_obstacles_tileset()
	_create_ground_tileset()
	_create_above_ground_tileset()

	EditorInterface.get_resource_filesystem().scan()
	print("All tilesets created successfully!")


# Creates the obstacles TileSet
func _create_obstacles_tileset() -> void:
	var tileset = TileSet.new()
	tileset.tile_size = TILE_SIZE

	# Custom data layers must exist before any tile data can be set
	tileset.add_custom_data_layer()
	tileset.set_custom_data_layer_name(0, CUSTOM_DATA_HEALTH)
	tileset.set_custom_data_layer_type(0, TYPE_INT)

	tileset.add_custom_data_layer()
	tileset.set_custom_data_layer_name(1, CUSTOM_DATA_INVINCIBLE)
	tileset.set_custom_data_layer_type(1, TYPE_BOOL)

	# The physics layer must exist before any collision shape can be set
	tileset.add_physics_layer()
	tileset.set_physics_layer_collision_layer(0, OBSTACLE_COLLISION_LAYER)
	tileset.set_physics_layer_collision_mask(0, 0)

	for texture_name in OBSTACLES:
		var path = OBSTACLE_TEXTURE % texture_name
		var atlas = _add_static_texture(tileset, path, texture_name, OBSTACLES[texture_name].get("rotates", false))

		if atlas != null:
			_set_obstacle_data(atlas, OBSTACLES[texture_name])

	_save_tileset(tileset, "Obstacles")


# The ids of the base tile (0) and of its rotation alternatives, if it has any
func _alternative_ids(atlas: TileSetAtlasSource) -> Array[int]:
	var ids: Array[int] = []

	for index in range(atlas.get_alternative_tiles_count(Vector2i.ZERO)):
		ids.append(atlas.get_alternative_tile_id(Vector2i.ZERO, index))

	return ids


# Sets the health and collision data on the base tile and all its rotation alternatives
func _set_obstacle_data(atlas: TileSetAtlasSource, properties: Dictionary) -> void:
	for alternative in _alternative_ids(atlas):
		var data = atlas.get_tile_data(Vector2i.ZERO, alternative)
		data.set_custom_data(CUSTOM_DATA_HEALTH, properties["health"])
		data.set_custom_data(CUSTOM_DATA_INVINCIBLE, properties["invincible"])

	_set_collisions(atlas, properties.get("collisions", true))


# Gives the base tile and all its rotation alternatives a full-tile collision
# shape (physics layer 0 must exist), or none if enabled is false
func _set_collisions(atlas: TileSetAtlasSource, enabled: bool) -> void:
	if not enabled:
		return

	# A square looks the same whatever the rotation
	var half = Vector2(TILE_SIZE) / 2.0
	var square = PackedVector2Array([
		Vector2(-half.x, -half.y),
		Vector2(half.x, -half.y),
		Vector2(half.x, half.y),
		Vector2(-half.x, half.y),
	])

	for alternative in _alternative_ids(atlas):
		var data = atlas.get_tile_data(Vector2i.ZERO, alternative)
		data.add_collision_polygon(0)
		data.set_collision_polygon_points(0, 0, square)


# Creates the complete ground TileSet
func _create_ground_tileset() -> void:
	var tileset = TileSet.new()
	tileset.tile_size = TILE_SIZE

	# The physics layer must exist before any collision shape can be set
	tileset.add_physics_layer()
	tileset.set_physics_layer_collision_layer(0, GROUND_COLLISION_LAYER)
	tileset.set_physics_layer_collision_mask(0, 0)

	# Physics layer 1: the liquids
	tileset.add_physics_layer()
	tileset.set_physics_layer_collision_layer(1, LIQUID_COLLISION_LAYER)
	tileset.set_physics_layer_collision_mask(1, 0)

	# Static ground textures
	_add_ground_textures(tileset, GROUND_TEXTURES)

	# Biome-specific grass
	for biome in BIOMES:
		var path = GRASS_TEXTURE % biome
		_add_static_texture(tileset, path, biome + "_Grass", GRASS_ROTATES)

	# Biome-specific animated water
	for biome in BIOMES:
		var path = WATER_TEXTURE % biome
		_add_animated_texture(tileset, path, biome + "_Water")

	# Animated Nether portal
	_add_animated_texture(tileset, NETHER_PORTAL_TEXTURE, "NetherPortal")

	# Newer static textures and lava
	_add_ground_textures(tileset, EXTRA_GROUND_TEXTURES)
	_add_animated_texture(tileset, LAVA_TEXTURE, "Lava")

	_save_tileset(tileset, "Ground")


# Adds static ground textures, with their collisions
func _add_ground_textures(tileset: TileSet, textures: Dictionary) -> void:
	for texture_name in textures:
		var path = GROUND_TEXTURE % texture_name
		var atlas = _add_static_texture(tileset, path, texture_name, textures[texture_name].get("rotates", false))

		if atlas != null:
			_set_collisions(atlas, textures[texture_name].get("collisions", false))


# Creates the above-ground TileSet
func _create_above_ground_tileset() -> void:
	var tileset = TileSet.new()
	tileset.tile_size = TILE_SIZE

	for biome in BIOMES:
		var path = LEAVES_TEXTURE % biome
		_add_static_texture(tileset, path, biome + "_Leaves", LEAVES_ROTATE)

	for texture_name in EXTRA_ABOVE_GROUND_TEXTURES:
		var path = ABOVE_GROUND_TEXTURE % texture_name
		_add_static_texture(tileset, path, texture_name, false)

	_save_tileset(tileset, "AboveGround")


# Adds a normal 16x16 texture, with rotation alternatives if rotates is true
# entry_name is the name shown in the TileSet editor (without the category prefix)
# Returns the created atlas source, or null if it failed
func _add_static_texture(tileset: TileSet, path: String, entry_name: String, rotates: bool) -> TileSetAtlasSource:
	var texture = load(path) as Texture2D

	if texture == null:
		push_error("Could not load texture: " + path)
		return null

	if texture.get_width() != TILE_SIZE.x or texture.get_height() != TILE_SIZE.y:
		push_error("Texture must be exactly 16x16: " + path)
		return null

	var atlas = TileSetAtlasSource.new()
	atlas.texture = texture
	atlas.texture_region_size = TILE_SIZE
	atlas.resource_name = entry_name

	_create_tile(atlas, rotates)

	tileset.add_source(atlas)
	print("Added texture: ", path, " (rotates)" if rotates else " (fixed)")

	return atlas



# Adds an animated vertical spritesheet
# entry_name is the name shown in the TileSet editor (without the category prefix)
func _add_animated_texture(tileset: TileSet, path: String, entry_name: String, animation_speed: float = 4.0) -> void:
	var texture = load(path) as Texture2D

	if texture == null:
		push_error("Could not load animated texture: " + path)
		return

	var image = texture.get_image()

	if image == null or image.is_empty():
		push_error("Could not read water texture: " + path)
		return

	if image.get_width() != TILE_SIZE.x:
		push_error("Animated spritesheet must be 16 pixels wide: " + path)
		return

	if image.get_height() % TILE_SIZE.y != 0:
		push_error("Animated spritesheet height must be a multiple of 16: " + path)
		return

	var frame_count = image.get_height() / TILE_SIZE.y

	if frame_count < 2:
		push_error("Animated spritesheet must contain multiple frames: " + path)
		return

	var atlas = TileSetAtlasSource.new()
	atlas.texture = texture
	atlas.texture_region_size = TILE_SIZE
	atlas.resource_name = entry_name

	atlas.create_tile(Vector2i.ZERO)

	# Configure the vertical animation
	atlas.set_tile_animation_columns(Vector2i.ZERO, 1)
	atlas.set_tile_animation_frames_count(Vector2i.ZERO, frame_count)
	atlas.set_tile_animation_speed(Vector2i.ZERO, animation_speed)

	tileset.add_source(atlas)

	if LIQUID_COLLISIONS and (entry_name.ends_with("_Water") or entry_name == "Lava"):
		var data = atlas.get_tile_data(Vector2i.ZERO, 0)
		data.add_collision_polygon(1)
		data.set_collision_polygon_points(1, 0, PackedVector2Array([
			Vector2(-8, -8), Vector2(8, -8), Vector2(8, 8), Vector2(-8, 8)]))

	print("Added animated texture: ", path)
	print("Animation frames: ", frame_count)



# Creates the tile, and four rotational alternatives if it rotates
func _create_tile(atlas: TileSetAtlasSource, rotates: bool) -> void:
	atlas.create_tile(Vector2i.ZERO)

	if not rotates:
		return

	for i in range(4):
		var id = i + 1
		atlas.create_alternative_tile(Vector2i.ZERO, id)

		var data = atlas.get_tile_data(Vector2i.ZERO, id)

		match i:
			0:
				pass
			1:
				data.transpose = true
				data.flip_h = true
			2:
				data.flip_h = true
				data.flip_v = true
			3:
				data.transpose = true
				data.flip_v = true


# Saves the generated TileSet
func _save_tileset(tileset: TileSet, tileset_name: String) -> void:
	var path = TILESET_NAME % tileset_name
	var error = ResourceSaver.save(tileset, path)

	if error == OK:
		print("Created tileset: ", path)
	else:
		push_error("Failed to save tileset: " + path)
